using System.Globalization;
using ClosedXML.Excel;
using ChargerStatistics.Web.Models;
using ChargerStatistics.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace ChargerStatistics.Web.Controllers;

public class DashboardController(IChargerStatisticsApiClient apiClient) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ExportMonthlyCosts(
        Guid installationId,
        int months,
        List<MonthlyCostInput> monthlyCostInputs)
    {
        var fileName = $"monthly-cost-registration-{DateTime.UtcNow:yyyyMMdd-HHmmss}.xlsx";
        var fileBytes = CreateMonthlyCostWorkbook(monthlyCostInputs);

        return File(
            fileBytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            fileName);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportMonthlyCosts(
        Guid installationId,
        int months,
        List<MonthlyCostInput> monthlyCostInputs,
        IFormFile? monthlyCostFile,
        CancellationToken cancellationToken = default)
    {
        var clampedMonths = Math.Clamp(months, 1, 12);

        if (monthlyCostFile is null || monthlyCostFile.Length == 0)
        {
            TempData["ErrorMessage"] = "Please choose an Excel file to import.";
            return RedirectToAction(nameof(Index), new
            {
                installationId,
                months = clampedMonths
            });
        }

        Dictionary<string, MonthlyCostInput> importedByMonth;
        try
        {
            await using var stream = monthlyCostFile.OpenReadStream();
            importedByMonth = ReadMonthlyCostsFromWorkbook(stream);
        }
        catch (InvalidDataException exception)
        {
            TempData["ErrorMessage"] = exception.Message;
            return RedirectToAction(nameof(Index), new
            {
                installationId,
                months = clampedMonths
            });
        }

        var viewModel = await LoadDashboardViewModelAsync(
            installationId,
            clampedMonths,
            chargerId: null,
            from: null,
            to: null,
            cancellationToken);

        if (viewModel.Overview is null)
        {
            return View(nameof(Index), viewModel);
        }

        var targetMonths = viewModel.MonthlyCostInputs
            .Select(x => x.Month)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var updatedMonths = importedByMonth.Keys.Count(targetMonths.Contains);
        var ignoredMonths = importedByMonth.Count - updatedMonths;
        var preservedMonths = targetMonths.Count - updatedMonths;

        viewModel.MonthlyCostInputs = viewModel.MonthlyCostInputs
            .Select(existing => importedByMonth.TryGetValue(existing.Month, out var imported)
                ? imported
                : existing)
            .ToList();

        TempData["StatusMessage"] =
            $"Monthly costs loaded from Excel. Updated: {updatedMonths}, ignored: {ignoredMonths}, preserved: {preservedMonths}. Review and click Save monthly costs to persist.";
        return View(nameof(Index), viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMonthlyCosts(
        Guid installationId,
        int months,
        List<MonthlyCostInput> monthlyCostInputs,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await apiClient.UpdateMonthlyCostsAsync(
                installationId,
                new UpsertMonthlyCostsRequest(monthlyCostInputs),
                cancellationToken);
            TempData["StatusMessage"] = "Monthly costs saved successfully.";
        }
        catch (HttpRequestException)
        {
            TempData["ErrorMessage"] = "Could not save monthly costs because the API is not reachable on localhost:5139.";
        }

        return RedirectToAction(nameof(Index), new
        {
            installationId,
            months = Math.Clamp(months, 1, 12)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Retry(Guid? installationId, int months = 12, CancellationToken cancellationToken = default)
    {
        var clampedMonths = Math.Clamp(months, 1, 12);
        var isHealthy = await apiClient.IsApiHealthyAsync(cancellationToken);

        if (isHealthy)
        {
            TempData["StatusMessage"] = "API is reachable. Reloading dashboard.";
        }
        else
        {
            TempData["ErrorMessage"] = "API is still not reachable on localhost:5139. Start the desktop app and try Retry again.";
        }

        return RedirectToAction(nameof(Index), new
        {
            installationId,
            months = clampedMonths
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sync(Guid installationId, int months = 12, CancellationToken cancellationToken = default)
    {
        try
        {
            await apiClient.SyncInstallationAsync(installationId, cancellationToken);
            TempData["StatusMessage"] = "Installation synced successfully. Dashboard refreshed.";
        }
        catch (HttpRequestException)
        {
            TempData["ErrorMessage"] = "Could not contact API on localhost:5139. Start the desktop app and try again.";
        }

        return RedirectToAction(nameof(Index), new
        {
            installationId,
            months = Math.Clamp(months, 1, 12)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        Guid? installationId,
        int months = 12,
        Guid? chargerId = null,
        string? from = null,
        string? to = null,
        CancellationToken cancellationToken = default)
    {
        var viewModel = await LoadDashboardViewModelAsync(
            installationId,
            months,
            chargerId,
            from,
            to,
            cancellationToken);

        return View(viewModel);
    }

    private async Task<DashboardViewModel> LoadDashboardViewModelAsync(
        Guid? installationId,
        int months,
        Guid? chargerId,
        string? from,
        string? to,
        CancellationToken cancellationToken)
    {
        var viewModel = new DashboardViewModel
        {
            Months = Math.Clamp(months, 1, 12)
        };

        try
        {
            viewModel.Installations = await apiClient.GetInstallationsAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            viewModel.ErrorMessage = "Could not contact API on localhost:5139. Start the desktop app and try again.";
            return viewModel;
        }

        if (viewModel.Installations.Count == 0)
        {
            return viewModel;
        }

        var selectedInstallation = installationId.HasValue &&
                                   viewModel.Installations.Any(x => x.InstallationId == installationId.Value)
            ? installationId.Value
            : viewModel.Installations[0].InstallationId;

        if (installationId.HasValue && selectedInstallation != installationId.Value)
        {
            TempData["StatusMessage"] = "Installation was reset. Showing the current installation.";
        }

        viewModel.SelectedInstallationId = selectedInstallation;
        viewModel.ExportUrl = apiClient.GetExportUrl(selectedInstallation, viewModel.Months);

        try
        {
            viewModel.Overview = await apiClient.GetOverviewAsync(selectedInstallation, viewModel.Months, cancellationToken);
            viewModel.MonthlyCostInputs = viewModel.Overview?.Months
                .Select(month =>
                {
                    var existing = viewModel.Overview.MonthlyCosts.FirstOrDefault(x => x.Month == month);
                    return new MonthlyCostInput(
                        month,
                        existing?.NetworkTotalCost ?? 0m,
                        existing?.ElectricityTotalCost ?? 0m,
                        existing?.TotalConsumptionKwh ?? 0m);
                })
                .ToList() ?? [];
        }
        catch (HttpRequestException)
        {
            viewModel.ErrorMessage = "Could not load overview from API on localhost:5139. Start the desktop app and try again.";
            return viewModel;
        }

        if (viewModel.Overview is not null && chargerId.HasValue)
        {
            var selectedCharger = viewModel.Overview.Chargers.FirstOrDefault(x => x.ChargerId == chargerId.Value);
            if (selectedCharger is not null)
            {
                var fromMonth = from ?? viewModel.Overview.Months.First();
                var toMonth = to ?? viewModel.Overview.Months.Last();

                viewModel.DrilldownChargerId = selectedCharger.ChargerId;
                viewModel.DrilldownFrom = fromMonth;
                viewModel.DrilldownTo = toMonth;
                try
                {
                    viewModel.Drilldown = await apiClient.GetDrilldownAsync(
                        selectedInstallation,
                        selectedCharger.ChargerId,
                        fromMonth,
                        toMonth,
                        cancellationToken);
                }
                catch (HttpRequestException)
                {
                    viewModel.ErrorMessage = "Could not load drilldown from API on localhost:5139. Start the desktop app and try again.";
                }
            }
        }

        return viewModel;
    }

    private static byte[] CreateMonthlyCostWorkbook(IReadOnlyList<MonthlyCostInput> monthlyCosts)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("MonthlyCostRegistration");

        worksheet.Cell(1, 1).Value = "Month";
        worksheet.Cell(1, 2).Value = "Elnät totalkostnad";
        worksheet.Cell(1, 3).Value = "El totalkostnad";
        worksheet.Cell(1, 4).Value = "Total förbrukning (kWh)";

        for (var i = 0; i < monthlyCosts.Count; i++)
        {
            var row = monthlyCosts[i];
            var excelRow = i + 2;
            worksheet.Cell(excelRow, 1).Value = row.Month;
            worksheet.Cell(excelRow, 2).Value = row.NetworkTotalCost;
            worksheet.Cell(excelRow, 3).Value = row.ElectricityTotalCost;
            worksheet.Cell(excelRow, 4).Value = row.TotalConsumptionKwh;
        }

        worksheet.Range(1, 1, 1, 4).Style.Font.Bold = true;
        worksheet.Columns(1, 4).AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static Dictionary<string, MonthlyCostInput> ReadMonthlyCostsFromWorkbook(Stream stream)
    {
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
                        ?? throw new InvalidDataException("Excel file does not contain any worksheet.");

        var range = worksheet.RangeUsed();
        if (range is null)
        {
            throw new InvalidDataException("Excel file is empty.");
        }

        var header = range.FirstRow();
        var monthColumn = FindColumn(header, "Month", "Månad");
        var networkCostColumn = FindColumn(header, "Elnät totalkostnad", "Network total cost");
        var electricityCostColumn = FindColumn(header, "El totalkostnad", "Electricity total cost");
        var consumptionColumn = FindColumn(header, "Total förbrukning (kWh)", "Total consumption (kWh)");

        if (monthColumn == 0 || networkCostColumn == 0 || electricityCostColumn == 0 || consumptionColumn == 0)
        {
            throw new InvalidDataException("Excel file has an invalid structure for monthly cost registration.");
        }

        var result = new Dictionary<string, MonthlyCostInput>(StringComparer.OrdinalIgnoreCase);
        var endRow = range.LastRow().RowNumber();

        for (var rowNumber = header.RowNumber() + 1; rowNumber <= endRow; rowNumber++)
        {
            var row = worksheet.Row(rowNumber);
            var month = row.Cell(monthColumn).GetString().Trim();
            if (string.IsNullOrWhiteSpace(month))
            {
                continue;
            }

            var networkCost = ParseDecimal(row.Cell(networkCostColumn));
            var electricityCost = ParseDecimal(row.Cell(electricityCostColumn));
            var consumption = ParseDecimal(row.Cell(consumptionColumn));

            result[month] = new MonthlyCostInput(month, networkCost, electricityCost, consumption);
        }

        return result;
    }

    private static int FindColumn(IXLRangeRow headerRow, params string[] expectedNames)
    {
        var normalizedExpectedNames = expectedNames
            .Select(NormalizeHeader)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var cell in headerRow.CellsUsed())
        {
            var header = NormalizeHeader(cell.GetString());
            if (normalizedExpectedNames.Contains(header))
            {
                return cell.Address.ColumnNumber;
            }
        }

        return 0;
    }

    private static string NormalizeHeader(string value)
    {
        var chars = value
            .ToLowerInvariant()
            .Where(char.IsLetterOrDigit)
            .ToArray();
        return new string(chars);
    }

    private static decimal ParseDecimal(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return 0m;
        }

        if (cell.TryGetValue<decimal>(out var numericValue))
        {
            return numericValue;
        }

        var text = cell.GetString().Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0m;
        }

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.GetCultureInfo("sv-SE"), out var svValue))
        {
            return svValue;
        }

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var invariantValue))
        {
            return invariantValue;
        }

        throw new InvalidDataException($"Could not parse decimal value '{text}' in Excel file.");
    }
}
