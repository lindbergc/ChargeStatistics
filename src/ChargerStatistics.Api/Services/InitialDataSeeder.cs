using ChargerStatistics.Api.Data;
using ChargerStatistics.Api.Models;
using ChargerStatistics.Api.Services.Zaptec;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ChargerStatistics.Api.Services
{
    public class InitialDataSeeder(
        AppDbContext dbContext,
        SyncService syncService,
        IOptions<ZaptecApiOptions> zaptecOptions)
    {
        public async Task SeedAsync(CancellationToken cancellationToken)
        {
            await dbContext.Database.EnsureCreatedAsync(cancellationToken);
            await EnsureMonthlyCostsTableAsync(cancellationToken);

            var configuredInstallationId = zaptecOptions.Value.InstallationId;
            var desiredZaptecInstallationId = !string.IsNullOrWhiteSpace(configuredInstallationId)
                ? configuredInstallationId
                : "ZAPTEC-DEMO-001";

            var existing = await dbContext.Installations.FirstOrDefaultAsync(cancellationToken);
            if (existing is null)
            {
                existing = new Installation
                {
                    ZaptecInstallationId = desiredZaptecInstallationId,
                    Name = $"Installation {desiredZaptecInstallationId}",
                    TimeZoneId = "Europe/Stockholm"
                };
                dbContext.Installations.Add(existing);
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            else if (!string.IsNullOrWhiteSpace(configuredInstallationId) && existing.ZaptecInstallationId != configuredInstallationId)
            {
                existing.ZaptecInstallationId = configuredInstallationId;
                if (string.IsNullOrWhiteSpace(existing.Name) || existing.Name.StartsWith("Installation ", StringComparison.OrdinalIgnoreCase))
                {
                    existing.Name = $"Installation {configuredInstallationId}";
                }

                await dbContext.SaveChangesAsync(cancellationToken);
            }

            await syncService.SyncInstallationAsync(existing.Id, cancellationToken);
        }

        private async Task EnsureMonthlyCostsTableAsync(CancellationToken cancellationToken)
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS "MonthlyCosts" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_MonthlyCosts" PRIMARY KEY,
                    "InstallationId" TEXT NOT NULL,
                    "Month" TEXT NOT NULL,
                    "NetworkTotalCost" REAL NOT NULL,
                    "ElectricityTotalCost" REAL NOT NULL,
                    "TotalConsumptionKwh" REAL NOT NULL,
                    CONSTRAINT "FK_MonthlyCosts_Installations_InstallationId" FOREIGN KEY ("InstallationId") REFERENCES "Installations" ("Id") ON DELETE CASCADE
                );
                """,
                cancellationToken);

            await dbContext.Database.ExecuteSqlRawAsync(
                """CREATE UNIQUE INDEX IF NOT EXISTS "IX_MonthlyCosts_InstallationId_Month" ON "MonthlyCosts" ("InstallationId", "Month");""",
                cancellationToken);
        }
    }
}
