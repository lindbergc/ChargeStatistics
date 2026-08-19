namespace ChargerStatistics.Api.Models;

public class MonthlyCost
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InstallationId { get; set; }
    public Installation Installation { get; set; } = null!;
    public DateOnly Month { get; set; }
    public decimal NetworkTotalCost { get; set; }
    public decimal ElectricityTotalCost { get; set; }
    public decimal TotalConsumptionKwh { get; set; }
}