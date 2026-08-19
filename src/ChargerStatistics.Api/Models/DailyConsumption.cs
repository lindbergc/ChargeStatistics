namespace ChargerStatistics.Api.Models;

public class DailyConsumption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChargerId { get; set; }
    public Charger Charger { get; set; } = null!;

    public DateOnly Date { get; set; }
    public decimal TotalKwh { get; set; }

    public bool IsMissingFilledZero { get; set; }
}
