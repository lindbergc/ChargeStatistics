namespace ChargerStatistics.Api.Contracts;

public record OverviewResponse(
    Guid InstallationId,
    string InstallationName,
    string TimeZone,
    DateOnly PeriodStartMonth,
    DateOnly PeriodEndMonth,
    IReadOnlyList<string> Months,
    decimal InstallationTotalKwh,
    IReadOnlyList<MonthlyCostValue> MonthlyCosts,
    IReadOnlyList<ChargerOverviewRow> Chargers);

public record ChargerOverviewRow(
    Guid ChargerId,
    string ChargerName,
    string? UserName,
    IReadOnlyList<MonthlyValue> MonthlyValues,
    decimal PeriodTotalKwh,
    decimal AveragePerMonthKwh,
    IReadOnlyList<MonthlyChargerCostValue> MonthlyCostValues,
    decimal PeriodTotalCost,
    decimal AveragePerMonthCost,
    int MonthsIncludedInAverage);

public record MonthlyValue(string Month, decimal TotalKwh);

public record MonthlyCostValue(
    string Month,
    decimal NetworkTotalCost,
    decimal ElectricityTotalCost,
    decimal TotalConsumptionKwh,
    decimal CostPerKwh);

public record MonthlyChargerCostValue(
    string Month,
    decimal TotalKwh,
    decimal Cost);
