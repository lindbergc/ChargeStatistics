using ChargerStatistics.Api.Data;
using ChargerStatistics.Api.Models;
using ChargerStatistics.Api.Services.Zaptec;
using Microsoft.EntityFrameworkCore;

namespace ChargerStatistics.Api.Services
{
    public class SyncService(AppDbContext dbContext, IZaptecClient zaptecClient)
    {
        public async Task<Installation> SyncInstallationAsync(Guid installationId, CancellationToken cancellationToken)
        {
            var installation = await dbContext.Installations
                .Include(x => x.Chargers)
                .FirstOrDefaultAsync(x => x.Id == installationId, cancellationToken)
                ?? throw new InvalidOperationException("Installation not found.");

            // Get the last day of the previous month (e.g., March 31 for April)
            var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
            var endDate = new DateOnly(today.Year, today.Month, 1).AddDays(-1);
            var fromDate = endDate.AddMonths(-13);

            var zaptecInstallation = await zaptecClient.GetInstallationAsync(installation.ZaptecInstallationId, cancellationToken);
            installation.Name = zaptecInstallation.InstallationName;

            // Remove chargers that no longer exist in Zaptec (e.g. leftover mock data)
            var liveChargerIds = zaptecInstallation.Chargers.Select(c => c.ZaptecChargerId).ToHashSet();
            var staleChargers = installation.Chargers.Where(c => !liveChargerIds.Contains(c.ZaptecChargerId)).ToList();
            if (staleChargers.Count > 0)
            {
                var staleChargerIds = staleChargers.Select(c => c.Id).ToList();
                var staleConsumptions = dbContext.DailyConsumptions.Where(d => staleChargerIds.Contains(d.ChargerId));
                dbContext.DailyConsumptions.RemoveRange(staleConsumptions);
                dbContext.Chargers.RemoveRange(staleChargers);
                foreach (var sc in staleChargers)
                    installation.Chargers.Remove(sc);
            }

            foreach (var zaptecCharger in zaptecInstallation.Chargers)
            {
                var charger = installation.Chargers.FirstOrDefault(x => x.ZaptecChargerId == zaptecCharger.ZaptecChargerId);
                if (charger is null)
                {
                    charger = new Charger
                    {
                        InstallationId = installation.Id,
                        ZaptecChargerId = zaptecCharger.ZaptecChargerId,
                        Name = zaptecCharger.ChargerName,
                        UserName = zaptecCharger.UserName,
                        FirstActiveDate = zaptecCharger.FirstActiveDate
                    };
                    installation.Chargers.Add(charger);
                }
                else
                {
                    charger.Name = zaptecCharger.ChargerName;
                    charger.UserName = zaptecCharger.UserName;
                    charger.FirstActiveDate = zaptecCharger.FirstActiveDate;
                }

                var dailyData = await zaptecClient.GetChargerDailyConsumptionsAsync(
                    installation.ZaptecInstallationId,
                    zaptecCharger.ZaptecChargerId,
                    fromDate,
                    endDate,
                    cancellationToken);

                // If the charger list didn't have a username, try the one extracted from charge history sessions
                if (string.IsNullOrWhiteSpace(charger.UserName) && zaptecClient is Services.Zaptec.RealZaptecClient realClient)
                {
                    var historyUserName = realClient.TryGetLastUserName(zaptecCharger.ZaptecChargerId);
                    if (!string.IsNullOrWhiteSpace(historyUserName))
                        charger.UserName = historyUserName;
                }

                foreach (var day in dailyData)
                {
                    var total = day.TotalKwh ?? 0m;

                    var entity = await dbContext.DailyConsumptions
                        .FirstOrDefaultAsync(x => x.ChargerId == charger.Id && x.Date == day.Date, cancellationToken);

                    if (entity is null)
                    {
                        entity = new DailyConsumption
                        {
                            Charger = charger,
                            Date = day.Date
                        };
                        dbContext.DailyConsumptions.Add(entity);
                    }

                    entity.TotalKwh = total;
                    entity.IsMissingFilledZero = day.TotalKwh is null;
                }
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            return installation;
        }
    }
}
