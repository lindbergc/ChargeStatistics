namespace ChargerStatistics.Api.Services.Zaptec
{
    public interface IZaptecClient
    {
        Task<ZaptecInstallationDto> GetInstallationAsync(string zaptecInstallationId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ZaptecDailyConsumptionDto>> GetChargerDailyConsumptionsAsync(
            string zaptecInstallationId,
            string zaptecChargerId,
            DateOnly fromDate,
            DateOnly toDate,
            CancellationToken cancellationToken);
    }

    public record ZaptecInstallationDto(string InstallationName, IReadOnlyList<ZaptecChargerDto> Chargers);
    public record ZaptecChargerDto(string ZaptecChargerId, string ChargerName, string? UserName, DateOnly FirstActiveDate);
    public record ZaptecDailyConsumptionDto(DateOnly Date, decimal? TotalKwh);
}
