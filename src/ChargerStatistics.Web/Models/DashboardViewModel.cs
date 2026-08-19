namespace ChargerStatistics.Web.Models;

public class DashboardViewModel
{
    public string? ErrorMessage { get; set; }
    public Guid? SelectedInstallationId { get; set; }
    public int Months { get; set; } = 12;
    public string? ExportUrl { get; set; }
    public IReadOnlyList<InstallationListItem> Installations { get; set; } = [];
    public OverviewResponse? Overview { get; set; }

    public Guid? DrilldownChargerId { get; set; }
    public string? DrilldownFrom { get; set; }
    public string? DrilldownTo { get; set; }
    public DrilldownResponse? Drilldown { get; set; }

    public List<MonthlyCostInput> MonthlyCostInputs { get; set; } = [];
}
