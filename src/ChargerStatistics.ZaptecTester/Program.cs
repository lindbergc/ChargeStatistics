using System.Text.Json;
using ChargerStatistics.ZaptecTester;
using Microsoft.Extensions.Configuration;

var cancellationToken = CancellationToken.None;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddJsonFile("appsettings.local.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var options = configuration.GetSection("Zaptec").Get<ZaptecOptions>() ?? new ZaptecOptions();
ApplyCliOverrides(args, options);
using var httpClient = new HttpClient();
var tester = new ZaptecApiTester(httpClient);

try
{
    Console.WriteLine("=== Zaptec API Tester ===");

    foreach (var warning in GetConfigurationWarnings(options))
    {
        Console.WriteLine($"[WARN] {warning}");
    }

    if (options.PrintAuthRequestDetails)
    {
        Console.WriteLine("--- OAuth request details (masked) ---");
        Console.WriteLine($"  URL: {options.TokenUrl}");
        Console.WriteLine("  Content-Type: application/x-www-form-urlencoded");

        foreach (var (key, value) in BuildAuthPayloadPreview(options))
        {
            Console.WriteLine($"  {key}: {value}");
        }
    }

    var token = await tester.GetAccessTokenAsync(options, cancellationToken);
    Console.WriteLine("[OK] OAuth token retrieved.");

    using var installation = await tester.GetInstallationAsync(options, token, cancellationToken);
    Console.WriteLine("[OK] GET /api/installation/{id} succeeded.");
    PrintJsonSummary("Installation", installation.RootElement);

    using var chargers = await tester.GetChargersAsync(options, token, cancellationToken);
    Console.WriteLine("[OK] GET /api/chargers?installationId=... succeeded.");
    PrintJsonSummary("Chargers", chargers.RootElement);

    var firstChargerId = ZaptecApiTester.TryGetFirstChargerId(chargers);
    if (string.IsNullOrWhiteSpace(firstChargerId))
    {
        Console.WriteLine("[WARN] No charger id found in chargers response, skipping /api/chargehistory test.");
        return;
    }

    using var history = await tester.GetChargeHistoryAsync(options, token, firstChargerId, cancellationToken);
    Console.WriteLine($"[OK] GET /api/chargehistory?ChargerId={firstChargerId} succeeded.");
    PrintJsonSummary("ChargeHistory", history.RootElement);
}
catch (Exception ex)
{
    Console.WriteLine("[ERROR] API test failed:");
    Console.WriteLine(ex.Message);
    Environment.ExitCode = 1;
}

return;

static void PrintJsonSummary(string title, JsonElement root)
{
    Console.WriteLine($"--- {title} summary ---");

    if (root.ValueKind == JsonValueKind.Object)
    {
        var count = 0;
        foreach (var property in root.EnumerateObject())
        {
            count++;
            if (count > 8)
            {
                Console.WriteLine("  ...");
                break;
            }

            Console.WriteLine($"  {property.Name}: {FormatValue(property.Value)}");
        }
    }
    else if (root.ValueKind == JsonValueKind.Array)
    {
        Console.WriteLine($"  array length: {root.GetArrayLength()}");
    }
    else
    {
        Console.WriteLine($"  {FormatValue(root)}");
    }
}

static string FormatValue(JsonElement value)
{
    return value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "null",
        JsonValueKind.Array => $"array[{value.GetArrayLength()}]",
        JsonValueKind.Object => "object",
        _ => value.GetRawText()
    };
}

static IEnumerable<(string Key, string Value)> BuildAuthPayloadPreview(ZaptecOptions options)
{
    if (options.UseClientCredentials)
    {
        yield return ("grant_type", "client_credentials");
        yield return ("client_id", Mask(options.ClientId));
        yield return ("client_secret", "***");
        yield break;
    }

    yield return ("grant_type", "password");
    yield return ("username", Mask(options.Username));
    yield return ("password", "***");
    yield return ("scope", options.Scope);
}

static string Mask(string value)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return "(empty)";
    }

    if (value.Length <= 4)
    {
        return "***";
    }

    return $"{value[..2]}***{value[^2..]}";
}

static void ApplyCliOverrides(string[] args, ZaptecOptions options)
{
    if (args.Any(x => string.Equals(x, "--no-auth-debug", StringComparison.OrdinalIgnoreCase)))
    {
        options.PrintAuthRequestDetails = false;
    }

    if (args.Any(x => string.Equals(x, "--auth-debug", StringComparison.OrdinalIgnoreCase)))
    {
        options.PrintAuthRequestDetails = true;
    }
}

static IEnumerable<string> GetConfigurationWarnings(ZaptecOptions options)
{
    if (options.UseClientCredentials)
    {
        if (string.IsNullOrWhiteSpace(options.ClientId))
        {
            yield return "Zaptec:ClientId saknas. Sätt miljövariabeln Zaptec__ClientId.";
        }

        if (string.IsNullOrWhiteSpace(options.ClientSecret))
        {
            yield return "Zaptec:ClientSecret saknas. Sätt miljövariabeln Zaptec__ClientSecret.";
        }

        yield break;
    }

    if (string.IsNullOrWhiteSpace(options.Username))
    {
        yield return "Zaptec:Username saknas. Sätt miljövariabeln Zaptec__Username.";
    }

    if (string.IsNullOrWhiteSpace(options.Password))
    {
        yield return "Zaptec:Password saknas. Sätt miljövariabeln Zaptec__Password.";
    }
}
