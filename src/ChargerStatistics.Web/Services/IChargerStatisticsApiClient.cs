using ChargerStatistics.Web.Models;

namespace ChargerStatistics.Web.Services;

public interface IChargerStatisticsApiClient
{
    Task<bool> IsApiHealthyAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<InstallationListItem>> GetInstallationsAsync(CancellationToken cancellationToken);
    Task<OverviewResponse?> GetOverviewAsync(Guid installationId, int months, CancellationToken cancellationToken);
    Task<DrilldownResponse?> GetDrilldownAsync(Guid installationId, Guid chargerId, string from, string to, CancellationToken cancellationToken);
    Task UpdateMonthlyCostsAsync(Guid installationId, UpsertMonthlyCostsRequest request, CancellationToken cancellationToken);
    Task SyncInstallationAsync(Guid installationId, CancellationToken cancellationToken);
    string GetExportUrl(Guid installationId, int months);
}
