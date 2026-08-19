using System.Net.Http.Json;
using ChargerStatistics.Web.Models;

namespace ChargerStatistics.Web.Services;

public class ChargerStatisticsApiClient(HttpClient httpClient) : IChargerStatisticsApiClient
{
    public async Task<bool> IsApiHealthyAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync("health", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<InstallationListItem>> GetInstallationsAsync(CancellationToken cancellationToken)
    {
        var result = await httpClient.GetFromJsonAsync<List<InstallationListItem>>("api/installations", cancellationToken);
        return result ?? [];
    }

    public Task<OverviewResponse?> GetOverviewAsync(Guid installationId, int months, CancellationToken cancellationToken)
    {
        return httpClient.GetFromJsonAsync<OverviewResponse>($"api/installations/{installationId}/overview?months={months}", cancellationToken);
    }

    public Task<DrilldownResponse?> GetDrilldownAsync(Guid installationId, Guid chargerId, string from, string to, CancellationToken cancellationToken)
    {
        return httpClient.GetFromJsonAsync<DrilldownResponse>(
            $"api/installations/{installationId}/chargers/{chargerId}/daily?from={from}&to={to}",
            cancellationToken);
    }

    public async Task UpdateMonthlyCostsAsync(Guid installationId, UpsertMonthlyCostsRequest request, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"api/installations/{installationId}/monthly-costs",
            request,
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task SyncInstallationAsync(Guid installationId, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsync($"api/installations/{installationId}/sync", null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public string GetExportUrl(Guid installationId, int months)
    {
        var relative = $"api/installations/{installationId}/export.xlsx?months={months}";
        return new Uri(httpClient.BaseAddress!, relative).ToString();
    }
}
