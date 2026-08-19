using ChargerStatistics.Api.Contracts;
using ChargerStatistics.Api.Data;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace ChargerStatistics.Api.Services
{
    public class ReportingService(AppDbContext dbContext)
    {
        public async Task<OverviewResponse> GetOverviewAsync(Guid installationId, int months, CancellationToken cancellationToken)
        {
            var installation = await dbContext.Installations
                .Include(x => x.Chargers)
                .ThenInclude(x => x.DailyConsumptions)
                .Include(x => x.MonthlyCosts)
                .FirstOrDefaultAsync(x => x.Id == installationId, cancellationToken)
                ?? throw new InvalidOperationException("Installation not found.");

            var monthsToUse = Math.Clamp(months, 1, 12);
            var previousMonth = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-1);
            var monthLabels = Enumerable.Range(0, monthsToUse)
                .Select(offset => previousMonth.AddMonths(-monthsToUse + 1 + offset))
                .ToList();

            var monthlyCosts = monthLabels.Select(month =>
            {
                var stored = installation.MonthlyCosts.FirstOrDefault(x => x.Month == month);
                var networkCost = stored?.NetworkTotalCost ?? 0m;
                var electricityCost = stored?.ElectricityTotalCost ?? 0m;
                var totalCost = networkCost + electricityCost;
                var totalConsumption = stored?.TotalConsumptionKwh ?? 0m;
                var hasValidInputs = networkCost > 0m && electricityCost > 0m && totalConsumption > 0m;
                var costPerKwh = hasValidInputs ? totalCost / totalConsumption : 0m;

                return new MonthlyCostValue(
                    month.ToString("yyyy-MM"),
                    decimal.Round(stored?.NetworkTotalCost ?? 0m, 2),
                    decimal.Round(stored?.ElectricityTotalCost ?? 0m, 2),
                    decimal.Round(totalConsumption, 3),
                    decimal.Round(costPerKwh, 4));
            }).ToList();

            var rows = new List<ChargerOverviewRow>();

            foreach (var charger in installation.Chargers.OrderBy(x => x.Name))
            {
                var firstEligibleMonth = new DateOnly(charger.FirstActiveDate.Year, charger.FirstActiveDate.Month, 1).AddMonths(1);
                var eligibleMonths = monthLabels.Where(x => x >= firstEligibleMonth).ToList();
                if (eligibleMonths.Count == 0)
                {
                    continue;
                }

                var byMonth = eligibleMonths.Select(month =>
                {
                    var start = month;
                    var end = month.AddMonths(1).AddDays(-1);
                    var days = charger.DailyConsumptions.Where(x => x.Date >= start && x.Date <= end).ToList();
                    var total = days.Sum(x => x.TotalKwh);
                    var monthCost = monthlyCosts.First(x => x.Month == month.ToString("yyyy-MM"));
                    return new
                    {
                        Month = month,
                        Value = new MonthlyValue(month.ToString("yyyy-MM"), total),
                        CostValue = new MonthlyChargerCostValue(
                            month.ToString("yyyy-MM"),
                            decimal.Round(total, 3),
                            decimal.Round(monthCost.CostPerKwh * total, 2)),
                        Days = days
                    };
                }).ToList();

                var periodTotal = byMonth.Sum(x => x.Value.TotalKwh);
                var trailingMonthsWithConsumption = byMonth
                    .AsEnumerable()
                    .Reverse()
                    .TakeWhile(x => x.Value.TotalKwh > 0m)
                    .ToList();
                var monthsWithConsumption = trailingMonthsWithConsumption.Count;
                var trailingConsumptionTotal = trailingMonthsWithConsumption.Sum(x => x.Value.TotalKwh);
                var avgPerMonth = monthsWithConsumption == 0 ? 0m : trailingConsumptionTotal / monthsWithConsumption;
                var periodTotalCost = byMonth.Sum(x => x.CostValue.Cost);
                var trailingCostTotal = trailingMonthsWithConsumption.Sum(x => x.CostValue.Cost);
                var avgPerMonthCost = monthsWithConsumption == 0 ? 0m : trailingCostTotal / monthsWithConsumption;

                rows.Add(new ChargerOverviewRow(
                    charger.Id,
                    charger.Name,
                    charger.UserName,
                    byMonth.Select(x => x.Value).ToList(),
                    decimal.Round(periodTotal, 3),
                    decimal.Round(avgPerMonth, 3),
                    byMonth.Select(x => x.CostValue).ToList(),
                    decimal.Round(periodTotalCost, 2),
                    decimal.Round(avgPerMonthCost, 2),
                    monthsWithConsumption));
            }

            var periodStart = monthLabels.First();
            var periodEnd = monthLabels.Last();
            var installationTotalKwh = installation.Chargers
                .SelectMany(x => x.DailyConsumptions)
                .Sum(x => x.TotalKwh);

            return new OverviewResponse(
                installation.Id,
                installation.Name,
                installation.TimeZoneId,
                periodStart,
                periodEnd,
                monthLabels.Select(x => x.ToString("yyyy-MM")).ToList(),
                decimal.Round(installationTotalKwh, 3),
                monthlyCosts,
                rows);
        }

        public async Task<DrilldownResponse> GetDrilldownAsync(
            Guid installationId,
            Guid chargerId,
            DateOnly fromMonth,
            DateOnly toMonth,
            CancellationToken cancellationToken)
        {
            var charger = await dbContext.Chargers
                .Include(x => x.DailyConsumptions)
                .FirstOrDefaultAsync(x => x.Id == chargerId && x.InstallationId == installationId, cancellationToken)
                ?? throw new InvalidOperationException("Charger not found.");

            var from = new DateOnly(fromMonth.Year, fromMonth.Month, 1);
            var to = new DateOnly(toMonth.Year, toMonth.Month, 1).AddMonths(1).AddDays(-1);
            var firstEligibleMonth = new DateOnly(charger.FirstActiveDate.Year, charger.FirstActiveDate.Month, 1).AddMonths(1);
            if (from < firstEligibleMonth)
            {
                from = firstEligibleMonth;
            }

            var days = charger.DailyConsumptions
                .Where(x => x.Date >= from && x.Date <= to)
                .OrderBy(x => x.Date)
                .ToList();

            var mapped = days
                .Select(day => new DailyRow(day.Date, day.TotalKwh, day.IsMissingFilledZero))
                .ToList();

            return new DrilldownResponse(charger.Id, charger.Name, charger.UserName, from, toMonth, mapped);
        }

        public async Task<byte[]> CreateOverviewExcelAsync(Guid installationId, int months, CancellationToken cancellationToken)
        {
            var overview = await GetOverviewAsync(installationId, months, cancellationToken);

            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Overview");

            var monthColumns = overview.Months;
            var col = 1;
            sheet.Cell(1, col++).Value = "Charger";
            sheet.Cell(1, col++).Value = "User";
            foreach (var month in monthColumns)
            {
                sheet.Cell(1, col++).Value = month;
            }

            sheet.Cell(1, col++).Value = "Period Total (kWh)";
            sheet.Cell(1, col++).Value = "Average / Month (kWh)";
            sheet.Cell(1, col).Value = "Months In Average";

            var rowIndex = 2;
            foreach (var charger in overview.Chargers)
            {
                var c = 1;
                sheet.Cell(rowIndex, c++).Value = charger.ChargerName;
                sheet.Cell(rowIndex, c++).Value = charger.UserName ?? string.Empty;

                foreach (var month in monthColumns)
                {
                    var found = charger.MonthlyValues.FirstOrDefault(x => x.Month == month);
                    var monthCell = sheet.Cell(rowIndex, c++);
                    monthCell.Value = found?.TotalKwh ?? 0m;
                    monthCell.Style.NumberFormat.Format = "0";
                }

                var totalCell = sheet.Cell(rowIndex, c++);
                totalCell.Value = charger.PeriodTotalKwh;
                totalCell.Style.NumberFormat.Format = "0";

                var avgCell = sheet.Cell(rowIndex, c++);
                avgCell.Value = charger.AveragePerMonthKwh;
                avgCell.Style.NumberFormat.Format = "0";

                sheet.Cell(rowIndex, c).Value = charger.MonthsIncludedInAverage;

                rowIndex++;
            }

            var installationTotalsByMonth = monthColumns
                .Select(month => overview.Chargers
                    .Sum(charger => charger.MonthlyValues.FirstOrDefault(x => x.Month == month)?.TotalKwh ?? 0m))
                .ToList();
            var installationPeriodTotal = installationTotalsByMonth.Sum();
            var installationMonthsInAverage = installationTotalsByMonth
                .AsEnumerable()
                .Reverse()
                .TakeWhile(x => x > 0m)
                .Count();
            var installationAveragePerMonth = installationMonthsInAverage == 0
                ? 0m
                : installationTotalsByMonth
                    .AsEnumerable()
                    .Reverse()
                    .TakeWhile(x => x > 0m)
                    .Sum() / installationMonthsInAverage;

            var totalCol = 1;
            sheet.Cell(rowIndex, totalCol++).Value = "Installation total";
            sheet.Cell(rowIndex, totalCol++).Value = string.Empty;

            foreach (var monthTotal in installationTotalsByMonth)
            {
                var monthTotalCell = sheet.Cell(rowIndex, totalCol++);
                monthTotalCell.Value = monthTotal;
                monthTotalCell.Style.NumberFormat.Format = "0";
            }

            var totalSumCell = sheet.Cell(rowIndex, totalCol++);
            totalSumCell.Value = installationPeriodTotal;
            totalSumCell.Style.NumberFormat.Format = "0";

            var averageCell = sheet.Cell(rowIndex, totalCol++);
            averageCell.Value = installationAveragePerMonth;
            averageCell.Style.NumberFormat.Format = "0";

            sheet.Cell(rowIndex, totalCol).Value = installationMonthsInAverage;
            sheet.Row(rowIndex).Style.Font.Bold = true;
            sheet.Row(rowIndex).Style.Fill.BackgroundColor = XLColor.LightGray;

            var metadata = workbook.Worksheets.Add("Metadata");
            metadata.Cell(1, 1).Value = "Missing data rule";
            metadata.Cell(1, 2).Value = "Filled as 0";
            metadata.Cell(2, 1).Value = "Period end";
            metadata.Cell(2, 2).Value = "Previous calendar month";
            metadata.Cell(3, 1).Value = "First month";
            metadata.Cell(3, 2).Value = "First active month excluded";

            var costsSheet = workbook.Worksheets.Add("Monthly Charger Costs");
            var costCol = 1;
            costsSheet.Cell(1, costCol++).Value = "Charger";
            costsSheet.Cell(1, costCol++).Value = "User";
            foreach (var month in monthColumns)
            {
                costsSheet.Cell(1, costCol++).Value = month;
            }

            costsSheet.Cell(1, costCol++).Value = "Period Total Cost";
            costsSheet.Cell(1, costCol++).Value = "Average / Month Cost";
            costsSheet.Cell(1, costCol).Value = "Months In Average";

            var costRowIndex = 2;
            foreach (var charger in overview.Chargers)
            {
                var c = 1;
                costsSheet.Cell(costRowIndex, c++).Value = charger.ChargerName;
                costsSheet.Cell(costRowIndex, c++).Value = charger.UserName ?? string.Empty;

                foreach (var month in monthColumns)
                {
                    var found = charger.MonthlyCostValues.FirstOrDefault(x => x.Month == month);
                    var monthCostCell = costsSheet.Cell(costRowIndex, c++);
                    monthCostCell.Value = found?.Cost ?? 0m;
                    monthCostCell.Style.NumberFormat.Format = "0.00";
                }

                var totalCostCell = costsSheet.Cell(costRowIndex, c++);
                totalCostCell.Value = charger.PeriodTotalCost;
                totalCostCell.Style.NumberFormat.Format = "0.00";

                var avgCostCell = costsSheet.Cell(costRowIndex, c++);
                avgCostCell.Value = charger.AveragePerMonthCost;
                avgCostCell.Style.NumberFormat.Format = "0.00";

                costsSheet.Cell(costRowIndex, c).Value = charger.MonthsIncludedInAverage;

                costRowIndex++;
            }

            var installationCostsByMonth = monthColumns
                .Select(month => overview.Chargers
                    .Sum(charger => charger.MonthlyCostValues.FirstOrDefault(x => x.Month == month)?.Cost ?? 0m))
                .ToList();
            var installationTotalCost = installationCostsByMonth.Sum();
            var installationTrailingCostTotal = installationCostsByMonth
                .AsEnumerable()
                .Reverse()
                .Take(installationMonthsInAverage)
                .Sum();
            var installationAverageCostPerMonth = installationMonthsInAverage == 0
                ? 0m
                : installationTrailingCostTotal / installationMonthsInAverage;

            var totalCostCol = 1;
            costsSheet.Cell(costRowIndex, totalCostCol++).Value = "Installation total";
            costsSheet.Cell(costRowIndex, totalCostCol++).Value = string.Empty;

            foreach (var monthCost in installationCostsByMonth)
            {
                var monthCostCell = costsSheet.Cell(costRowIndex, totalCostCol++);
                monthCostCell.Value = monthCost;
                monthCostCell.Style.NumberFormat.Format = "0.00";
            }

            var installationTotalCostCell = costsSheet.Cell(costRowIndex, totalCostCol++);
            installationTotalCostCell.Value = installationTotalCost;
            installationTotalCostCell.Style.NumberFormat.Format = "0.00";

            var installationAverageCostCell = costsSheet.Cell(costRowIndex, totalCostCol++);
            installationAverageCostCell.Value = installationAverageCostPerMonth;
            installationAverageCostCell.Style.NumberFormat.Format = "0.00";

            costsSheet.Cell(costRowIndex, totalCostCol).Value = installationMonthsInAverage;
            costsSheet.Row(costRowIndex).Style.Font.Bold = true;
            costsSheet.Row(costRowIndex).Style.Fill.BackgroundColor = XLColor.LightGray;

            sheet.Columns().AdjustToContents();
            metadata.Columns().AdjustToContents();
            costsSheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }
    }
}
