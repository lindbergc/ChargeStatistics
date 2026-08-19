namespace ChargerStatistics.Api.Models;

public class Charger
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InstallationId { get; set; }
    public Installation Installation { get; set; } = null!;

    public string ZaptecChargerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public DateOnly FirstActiveDate { get; set; }

    public ICollection<DailyConsumption> DailyConsumptions { get; set; } = [];
}
