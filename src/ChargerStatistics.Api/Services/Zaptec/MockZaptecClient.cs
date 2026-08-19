namespace ChargerStatistics.Api.Services.Zaptec
{
    public class MockZaptecClient : IZaptecClient
    {
        public Task<ZaptecInstallationDto> GetInstallationAsync(string zaptecInstallationId, CancellationToken cancellationToken)
        {
            var chargers = new List<ZaptecChargerDto>
            {
                new($"{zaptecInstallationId}-CH-01", "Charger 01 (Night User)", "Anna Svensson", new DateOnly(2024, 2, 10)),
                new($"{zaptecInstallationId}-CH-02", "Charger 02", "Erik Lind", new DateOnly(2024, 4, 3)),
                new($"{zaptecInstallationId}-CH-03", "Charger 03", "Karin Holm", new DateOnly(2024, 6, 15)),
                new($"{zaptecInstallationId}-CH-04", "Charger 04", null, new DateOnly(2024, 8, 1)),
                new($"{zaptecInstallationId}-CH-05", "Charger 05", "Mikael Berg", new DateOnly(2025, 1, 20)),
                new($"{zaptecInstallationId}-CH-06", "Charger 06 (New Oct)", "Sofia Bergström", new DateOnly(2025, 10, 15))
            };

            return Task.FromResult(new ZaptecInstallationDto($"Installation {zaptecInstallationId}", chargers));
        }

        public Task<IReadOnlyList<ZaptecDailyConsumptionDto>> GetChargerDailyConsumptionsAsync(
            string zaptecInstallationId,
            string zaptecChargerId,
            DateOnly fromDate,
            DateOnly toDate,
            CancellationToken cancellationToken)
        {
            var random = new Random(HashCode.Combine(zaptecInstallationId, zaptecChargerId));
            var list = new List<ZaptecDailyConsumptionDto>();

            for (var date = fromDate; date <= toDate; date = date.AddDays(1))
            {
                if (random.NextDouble() < 0.04)
                {
                    list.Add(new ZaptecDailyConsumptionDto(date, null));
                    continue;
                }

                var dayFactor = (decimal)(0.8 + random.NextDouble() * 1.8);
                var monthlySeason = date.Month is 11 or 12 or 1 or 2 ? 1.2m : 1.0m;
                var total = Math.Round(8.5m * dayFactor * monthlySeason, 3);

                list.Add(new ZaptecDailyConsumptionDto(date, total));
            }

            return Task.FromResult<IReadOnlyList<ZaptecDailyConsumptionDto>>(list);
        }
    }
}
