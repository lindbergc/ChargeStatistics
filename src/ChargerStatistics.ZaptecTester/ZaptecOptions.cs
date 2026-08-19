namespace ChargerStatistics.ZaptecTester;

public class ZaptecOptions
{
    public string BaseUrl { get; set; } = "https://api.zaptec.com";
    public string TokenUrl { get; set; } = "https://api.zaptec.com/oauth/token";
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string InstallationId { get; set; } = string.Empty;
    public DateTimeOffset From { get; set; } = DateTimeOffset.UtcNow.AddDays(-30);
    public DateTimeOffset To { get; set; } = DateTimeOffset.UtcNow;
    public int PageSize { get; set; } = 10;
    public int PageIndex { get; set; } = 0;
    public bool PrintAuthRequestDetails { get; set; } = true;
    public bool UseClientCredentials { get; set; } = true;
    public string Scope { get; set; } = "openid";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
