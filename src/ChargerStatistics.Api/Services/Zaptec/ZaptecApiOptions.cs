namespace ChargerStatistics.Api.Services.Zaptec
{
    public class ZaptecApiOptions
    {
        public bool UseMock { get; set; } = false;
        public string InstallationId { get; set; } = string.Empty;
        public string BaseUrl { get; set; } = "https://api.zaptec.com";
        public string TokenUrl { get; set; } = "https://api.zaptec.com/oauth/token";
        public bool UseClientCredentials { get; set; }
        public string Scope { get; set; } = "openid";
        public string ClientId { get; set; } = string.Empty;
        public string ClientSecret { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public int PageSize { get; set; } = 100;
    }
}
