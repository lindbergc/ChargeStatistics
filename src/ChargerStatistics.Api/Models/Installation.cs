namespace ChargerStatistics.Api.Models;

public class Installation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ZaptecInstallationId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = "Europe/Stockholm";

    public ICollection<Charger> Chargers { get; set; } = [];
    public ICollection<MonthlyCost> MonthlyCosts { get; set; } = [];
}
