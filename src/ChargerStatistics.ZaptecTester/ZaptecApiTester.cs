using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChargerStatistics.ZaptecTester;

public class ZaptecApiTester(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public async Task<string> GetAccessTokenAsync(ZaptecOptions options, CancellationToken cancellationToken)
    {
        ValidateAuthOptions(options);

        var payload = options.UseClientCredentials
            ? new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = options.ClientId,
                ["client_secret"] = options.ClientSecret
            }
            : new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["username"] = options.Username,
                ["password"] = options.Password,
                ["scope"] = options.Scope
            };

        using var request = new HttpRequestMessage(HttpMethod.Post, options.TokenUrl)
        {
            Content = new FormUrlEncodedContent(payload)
        };

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"OAuth token request failed ({(int)response.StatusCode}): {body}");
        }

        var token = JsonSerializer.Deserialize<TokenResponse>(body, JsonOptions)?.AccessToken;
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("OAuth token response did not contain an access_token.");
        }

        return token;
    }

    public async Task<JsonDocument> GetInstallationAsync(ZaptecOptions options, string accessToken, CancellationToken cancellationToken)
    {
        EnsureConfigured(options);
        var endpoint = $"{options.BaseUrl.TrimEnd('/')}/api/installation/{Uri.EscapeDataString(options.InstallationId)}";
        return await SendJsonAsync(endpoint, accessToken, cancellationToken);
    }

    public async Task<JsonDocument> GetChargersAsync(ZaptecOptions options, string accessToken, CancellationToken cancellationToken)
    {
        EnsureConfigured(options);
        var endpoint = $"{options.BaseUrl.TrimEnd('/')}/api/chargers?installationId={Uri.EscapeDataString(options.InstallationId)}";
        return await SendJsonAsync(endpoint, accessToken, cancellationToken);
    }

    public async Task<JsonDocument> GetChargeHistoryAsync(
        ZaptecOptions options,
        string accessToken,
        string chargerId,
        CancellationToken cancellationToken)
    {
        EnsureConfigured(options);
        var endpoint =
            $"{options.BaseUrl.TrimEnd('/')}/api/chargehistory" +
            $"?ChargerId={Uri.EscapeDataString(chargerId)}" +
            $"&From={Uri.EscapeDataString(options.From.UtcDateTime.ToString("O"))}" +
            $"&To={Uri.EscapeDataString(options.To.UtcDateTime.ToString("O"))}" +
            $"&GroupBy=0&DetailLevel=0" +
            $"&PageSize={options.PageSize}&PageIndex={options.PageIndex}";

        return await SendJsonAsync(endpoint, accessToken, cancellationToken);
    }

    public static string? TryGetFirstChargerId(JsonDocument chargers)
    {
        var root = chargers.RootElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                if (TryReadChargerId(item, out var chargerId))
                {
                    return chargerId;
                }
            }
        }

        if (TryGetPropertyIgnoreCase(root, "data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                if (TryReadChargerId(item, out var chargerId))
                {
                    return chargerId;
                }
            }
        }

        return null;
    }

    private static bool TryReadChargerId(JsonElement element, out string chargerId)
    {
        if (TryGetPropertyIgnoreCase(element, "id", out var idProp) && idProp.ValueKind == JsonValueKind.String)
        {
            chargerId = idProp.GetString()!;
            return !string.IsNullOrWhiteSpace(chargerId);
        }

        if (TryGetPropertyIgnoreCase(element, "chargerId", out var chargerIdProp) && chargerIdProp.ValueKind == JsonValueKind.String)
        {
            chargerId = chargerIdProp.GetString()!;
            return !string.IsNullOrWhiteSpace(chargerId);
        }

        chargerId = string.Empty;
        return false;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private async Task<JsonDocument> SendJsonAsync(string endpoint, string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"GET {endpoint} failed ({(int)response.StatusCode}): {body}");
        }

        return JsonDocument.Parse(body);
    }

    private static void EnsureConfigured(ZaptecOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            throw new InvalidOperationException("Zaptec:BaseUrl is required.");
        }

        if (string.IsNullOrWhiteSpace(options.InstallationId))
        {
            throw new InvalidOperationException("Zaptec:InstallationId is required.");
        }
    }

    private static void ValidateAuthOptions(ZaptecOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.TokenUrl))
        {
            throw new InvalidOperationException("Zaptec:TokenUrl is required.");
        }

        if (options.UseClientCredentials)
        {
            if (string.IsNullOrWhiteSpace(options.ClientId))
            {
                throw new InvalidOperationException("Zaptec:ClientId is required when UseClientCredentials=true.");
            }

            if (string.IsNullOrWhiteSpace(options.ClientSecret))
            {
                throw new InvalidOperationException("Zaptec:ClientSecret is required when UseClientCredentials=true.");
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(options.Username) || string.IsNullOrWhiteSpace(options.Password))
            {
                throw new InvalidOperationException("Zaptec:Username and Zaptec:Password are required when UseClientCredentials=false.");
            }

            if (string.IsNullOrWhiteSpace(options.Scope))
            {
                throw new InvalidOperationException("Zaptec:Scope is required when UseClientCredentials=false.");
            }
        }
    }

    private sealed class TokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;
    }
}
