namespace ChargerStatistics.Web.Models;

public record InstallationListItem(Guid InstallationId, string Name, string ZaptecInstallationId, string TimeZone);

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

public record UpsertMonthlyCostsRequest(IReadOnlyList<MonthlyCostInput> MonthlyCosts);

public record MonthlyCostInput(
    string Month,
    decimal NetworkTotalCost,
    decimal ElectricityTotalCost,
    decimal TotalConsumptionKwh);

public record DrilldownResponse(
    Guid ChargerId,
    string ChargerName,
    string? UserName,
    DateOnly FromMonth,
    DateOnly ToMonth,
    IReadOnlyList<DailyRow> Days);

public record DailyRow(
    DateOnly Date,
    decimal TotalKwh,
    bool IsMissingFilledZero);
