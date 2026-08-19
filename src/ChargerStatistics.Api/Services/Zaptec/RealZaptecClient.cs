using Microsoft.Extensions.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChargerStatistics.Api.Services.Zaptec;

public class RealZaptecClient(
    IHttpClientFactory httpClientFactory,
    IOptions<ZaptecApiOptions> options,
    ILogger<RealZaptecClient> logger) : IZaptecClient
{
    private readonly ZaptecApiOptions _options = options.Value;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _accessTokenExpiresAt = DateTimeOffset.MinValue;
    // Populated during GetChargerDailyConsumptionsAsync — username from most recent session per charger ID
    private readonly Dictionary<string, string?> _lastUserNames = new();

    public async Task<ZaptecInstallationDto> GetInstallationAsync(string zaptecInstallationId, CancellationToken cancellationToken)
    {
        var installation = await GetJsonAsync($"{_options.BaseUrl.TrimEnd('/')}/api/installation/{Uri.EscapeDataString(zaptecInstallationId)}", cancellationToken);
        var chargersJson = await GetJsonAsync($"{_options.BaseUrl.TrimEnd('/')}/api/chargers?installationId={Uri.EscapeDataString(zaptecInstallationId)}", cancellationToken);

        var installationName = TryGetStringIgnoreCase(installation.RootElement, "name")
            ?? TryGetStringIgnoreCase(installation.RootElement, "installationName")
            ?? $"Installation {zaptecInstallationId}";

        var chargers = ParseChargers(chargersJson.RootElement);
        if (chargers.Count == 0)
        {
            throw new InvalidOperationException("No chargers returned from Zaptec for this installation.");
        }

        return new ZaptecInstallationDto(installationName, chargers);
    }

    public async Task<IReadOnlyList<ZaptecDailyConsumptionDto>> GetChargerDailyConsumptionsAsync(
        string zaptecInstallationId,
        string zaptecChargerId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(_options.PageSize, 10, 100);
        var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);
        var toUtc = toDate.ToDateTime(new TimeOnly(23, 59, 59), DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

        var totalByDate = new Dictionary<DateOnly, decimal>();

        // Track the most recent session's user name
        DateTimeOffset? latestSessionStart = null;
        string? latestUserName = null;

        var pageIndex = 0;
        var pages = 1;

        while (pageIndex < pages)
        {
            var endpoint =
                $"{_options.BaseUrl.TrimEnd('/')}/api/chargehistory" +
                $"?ChargerId={Uri.EscapeDataString(zaptecChargerId)}" +
                $"&From={Uri.EscapeDataString(fromUtc)}" +
                $"&To={Uri.EscapeDataString(toUtc)}" +
                $"&GroupBy=0&DetailLevel=0" +
                $"&PageSize={pageSize}&PageIndex={pageIndex}";

            using var historyDoc = await GetJsonAsync(endpoint, cancellationToken);
            pages = TryGetIntIgnoreCase(historyDoc.RootElement, "pages") ?? 1;

            if (TryGetPropertyIgnoreCase(historyDoc.RootElement, "data", out var data) && data.ValueKind == JsonValueKind.Array)
            {
                foreach (var session in data.EnumerateArray())
                {
                    var energy = TryGetDecimalIgnoreCase(session, "energy");
                    if (energy is null || energy <= 0m)
                    {
                        continue;
                    }

                    var start = TryGetDateTimeOffsetIgnoreCase(session, "startDateTime");
                    if (start is null)
                    {
                        continue;
                    }

                    var date = DateOnly.FromDateTime(start.Value.UtcDateTime);
                    totalByDate[date] = totalByDate.GetValueOrDefault(date) + energy.Value;

                    // Capture user name from the most recent session
                    if (latestSessionStart is null || start.Value > latestSessionStart.Value)
                    {
                        var sessionUser = TryGetStringIgnoreCase(session, "userFullName")
                            ?? TryGetStringIgnoreCase(session, "userName")
                            ?? TryGetStringIgnoreCase(session, "userEmail");
                        if (!string.IsNullOrWhiteSpace(sessionUser))
                        {
                            latestSessionStart = start.Value;
                            latestUserName = sessionUser;
                        }
                    }
                }
            }

            pageIndex++;
        }

        _lastUserNames[zaptecChargerId] = latestUserName;

        var result = new List<ZaptecDailyConsumptionDto>();
        for (var date = fromDate; date <= toDate; date = date.AddDays(1))
        {
            if (totalByDate.TryGetValue(date, out var total))
            {
                result.Add(new ZaptecDailyConsumptionDto(date, decimal.Round(total, 3)));
            }
            else
            {
                result.Add(new ZaptecDailyConsumptionDto(date, null));
            }
        }

        return result;
    }

    // Returns the username collected from charge history for a given charger ID (populated after GetChargerDailyConsumptionsAsync)
    public string? TryGetLastUserName(string zaptecChargerId) =>
        _lastUserNames.TryGetValue(zaptecChargerId, out var name) ? name : null;

    private static List<ZaptecChargerDto> ParseChargers(JsonElement root)
    {
        var chargersArray = root;
        if (root.ValueKind == JsonValueKind.Object && TryGetPropertyIgnoreCase(root, "data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            chargersArray = data;
        }

        var chargers = new List<ZaptecChargerDto>();
        if (chargersArray.ValueKind != JsonValueKind.Array)
        {
            return chargers;
        }

        foreach (var item in chargersArray.EnumerateArray())
        {
            var id = TryGetStringIgnoreCase(item, "id") ?? TryGetStringIgnoreCase(item, "chargerId");
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            var name = TryGetStringIgnoreCase(item, "name")
                ?? TryGetStringIgnoreCase(item, "deviceName")
                ?? id;

            var userName = TryGetStringIgnoreCase(item, "activeUserFullName")
                ?? TryGetStringIgnoreCase(item, "userFullName")
                ?? TryGetStringIgnoreCase(item, "userName");

            var firstActiveDate = TryGetDateOnlyIgnoreCase(item, "createdOnDateTime")
                ?? TryGetDateOnlyIgnoreCase(item, "firstSeen")
                ?? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-13));

            chargers.Add(new ZaptecChargerDto(id, name, userName, firstActiveDate));
        }

        return chargers;
    }

    private async Task<JsonDocument> GetJsonAsync(string endpoint, CancellationToken cancellationToken)
    {
        var token = await GetAccessTokenAsync(cancellationToken);
        var client = httpClientFactory.CreateClient("Zaptec");

        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        string endpointLabel = "other";
        if (endpoint.Contains("/api/chargehistory", StringComparison.OrdinalIgnoreCase))
        {
            endpointLabel = "chargehistory";
        }
        else if (endpoint.Contains("/api/chargers", StringComparison.OrdinalIgnoreCase))
        {
            endpointLabel = "chargers";
        }
        else if (endpoint.Contains("/api/installation", StringComparison.OrdinalIgnoreCase))
        {
            endpointLabel = "installation";
        }

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "Zaptec GET failed. EndpointType={EndpointType}, Url={Url}, Status={StatusCode}",
                endpointLabel,
                endpoint,
                (int)response.StatusCode);

            throw new InvalidOperationException($"GET {endpoint} failed ({(int)response.StatusCode}): {body}");
        }

        return JsonDocument.Parse(body);
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_accessToken) && _accessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
        {
            return _accessToken;
        }

        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (!string.IsNullOrWhiteSpace(_accessToken) && _accessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
            {
                return _accessToken;
            }

            var payload = _options.UseClientCredentials
                ? new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = _options.ClientId,
                    ["client_secret"] = _options.ClientSecret
                }
                : new Dictionary<string, string>
                {
                    ["grant_type"] = "password",
                    ["username"] = _options.Username,
                    ["password"] = _options.Password,
                    ["scope"] = _options.Scope
                };

            var client = httpClientFactory.CreateClient("Zaptec");
            using var request = new HttpRequestMessage(HttpMethod.Post, _options.TokenUrl)
            {
                Content = new FormUrlEncodedContent(payload)
            };

            using var response = await client.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Zaptec token request failed ({(int)response.StatusCode}): {body}");
            }

            var tokenResponse = JsonSerializer.Deserialize<TokenResponse>(body, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? throw new InvalidOperationException("Failed to parse Zaptec token response.");

            if (string.IsNullOrWhiteSpace(tokenResponse.AccessToken))
            {
                throw new InvalidOperationException("Zaptec token response missing access_token.");
            }

            _accessToken = tokenResponse.AccessToken;
            var expiresIn = tokenResponse.ExpiresIn <= 0 ? 3600 : tokenResponse.ExpiresIn;
            _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresIn);
            return _accessToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? TryGetStringIgnoreCase(JsonElement element, string name)
    {
        return TryGetPropertyIgnoreCase(element, name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static int? TryGetIntIgnoreCase(JsonElement element, string name)
    {
        return TryGetPropertyIgnoreCase(element, name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed)
            ? parsed
            : null;
    }

    private static decimal? TryGetDecimalIgnoreCase(JsonElement element, string name)
    {
        if (!TryGetPropertyIgnoreCase(element, name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var parsedDecimal))
        {
            return parsedDecimal;
        }

        if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedString))
        {
            return parsedString;
        }

        return null;
    }

    private static DateTimeOffset? TryGetDateTimeOffsetIgnoreCase(JsonElement element, string name)
    {
        if (!TryGetPropertyIgnoreCase(element, name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static DateOnly? TryGetDateOnlyIgnoreCase(JsonElement element, string name)
    {
        var dateTime = TryGetDateTimeOffsetIgnoreCase(element, name);
        return dateTime is null ? null : DateOnly.FromDateTime(dateTime.Value.UtcDateTime);
    }

    private sealed class TokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; init; }
    }
}
