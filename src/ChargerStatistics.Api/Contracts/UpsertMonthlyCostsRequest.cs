namespace ChargerStatistics.Api.Contracts;

public record UpsertMonthlyCostsRequest(IReadOnlyList<MonthlyCostInput> MonthlyCosts);

public record MonthlyCostInput(
    string Month,
    decimal NetworkTotalCost,
    decimal ElectricityTotalCost,
    decimal TotalConsumptionKwh);