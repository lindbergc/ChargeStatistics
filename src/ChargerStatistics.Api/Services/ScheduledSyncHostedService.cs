using ChargerStatistics.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ChargerStatistics.Api.Services
{
    public class ScheduledSyncHostedService(IServiceProvider serviceProvider, ILogger<ScheduledSyncHostedService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = serviceProvider.CreateScope();
                    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var syncService = scope.ServiceProvider.GetRequiredService<SyncService>();

                    var installationIds = await dbContext.Installations.Select(x => x.Id).ToListAsync(stoppingToken);
                    foreach (var installationId in installationIds)
                    {
                        await syncService.SyncInstallationAsync(installationId, stoppingToken);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Scheduled sync failed.");
                }

                await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
            }
        }
    }
}
