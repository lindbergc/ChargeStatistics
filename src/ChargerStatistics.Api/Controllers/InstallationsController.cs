using ChargerStatistics.Api.Services;
using ChargerStatistics.Api.Data;
using ChargerStatistics.Api.Contracts;
using ChargerStatistics.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargerStatistics.Api.Controllers;

[ApiController]
[Route("api/installations")]
public class InstallationsController(
    ReportingService reportingService,
    SyncService syncService,
    AppDbContext dbContext,
    InitialDataSeeder initialDataSeeder) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetInstallations(CancellationToken cancellationToken = default)
    {
        var result = await dbContext.Installations
            .OrderBy(x => x.Name)
            .Select(x => new InstallationListItem(x.Id, x.Name, x.ZaptecInstallationId, x.TimeZoneId))
            .ToListAsync(cancellationToken);

        return Ok(result);
    }

    [HttpGet("{installationId:guid}/overview")]
    public async Task<IActionResult> GetOverview(Guid installationId, [FromQuery] int months = 12, CancellationToken cancellationToken = default)
    {
        var result = await reportingService.GetOverviewAsync(installationId, months, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{installationId:guid}/chargers/{chargerId:guid}/daily")]
    public async Task<IActionResult> GetDailyDrilldown(
        Guid installationId,
        Guid chargerId,
        [FromQuery] string from,
        [FromQuery] string to,
        CancellationToken cancellationToken = default)
    {
        if (!DateOnly.TryParse($"{from}-01", out var fromMonth) || !DateOnly.TryParse($"{to}-01", out var toMonth))
        {
            return BadRequest("Query parameters 'from' and 'to' must be YYYY-MM.");
        }

        var result = await reportingService.GetDrilldownAsync(installationId, chargerId, fromMonth, toMonth, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{installationId:guid}/export.xlsx")]
    public async Task<IActionResult> ExportOverview(Guid installationId, [FromQuery] int months = 12, CancellationToken cancellationToken = default)
    {
        var bytes = await reportingService.CreateOverviewExcelAsync(installationId, months, cancellationToken);
        var fileName = $"charger-overview-{DateTime.UtcNow:yyyyMMddHHmmss}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HttpPost("{installationId:guid}/monthly-costs")]
    public async Task<IActionResult> UpsertMonthlyCosts(
        Guid installationId,
        [FromBody] UpsertMonthlyCostsRequest request,
        CancellationToken cancellationToken = default)
    {
        var installationExists = await dbContext.Installations
            .AnyAsync(x => x.Id == installationId, cancellationToken);
        if (!installationExists)
        {
            return NotFound();
        }

        var normalizedInputs = new List<(DateOnly Month, MonthlyCostInput Input)>();
        foreach (var monthlyCost in request.MonthlyCosts)
        {
            if (!DateOnly.TryParse($"{monthlyCost.Month}-01", out var parsedMonth))
            {
                ModelState.AddModelError(nameof(request.MonthlyCosts), $"Month '{monthlyCost.Month}' must be YYYY-MM.");
                continue;
            }

            if (monthlyCost.NetworkTotalCost < 0m)
            {
                ModelState.AddModelError(nameof(request.MonthlyCosts), $"Network total cost for {monthlyCost.Month} cannot be negative.");
            }

            if (monthlyCost.ElectricityTotalCost < 0m)
            {
                ModelState.AddModelError(nameof(request.MonthlyCosts), $"Electricity total cost for {monthlyCost.Month} cannot be negative.");
            }

            if (monthlyCost.TotalConsumptionKwh < 0m)
            {
                ModelState.AddModelError(nameof(request.MonthlyCosts), $"Total consumption for {monthlyCost.Month} cannot be negative.");
            }

            normalizedInputs.Add((new DateOnly(parsedMonth.Year, parsedMonth.Month, 1), monthlyCost));
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var months = normalizedInputs.Select(x => x.Month).Distinct().ToList();
        var existingRows = await dbContext.MonthlyCosts
            .Where(x => x.InstallationId == installationId && months.Contains(x.Month))
            .ToListAsync(cancellationToken);

        foreach (var (month, input) in normalizedInputs)
        {
            var existing = existingRows.FirstOrDefault(x => x.Month == month);
            if (existing is null)
            {
                existing = new MonthlyCost
                {
                    InstallationId = installationId,
                    Month = month
                };
                dbContext.MonthlyCosts.Add(existing);
                existingRows.Add(existing);
            }

            existing.NetworkTotalCost = input.NetworkTotalCost;
            existing.ElectricityTotalCost = input.ElectricityTotalCost;
            existing.TotalConsumptionKwh = input.TotalConsumptionKwh;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("{installationId:guid}/sync")]
    public async Task<IActionResult> Sync(Guid installationId, CancellationToken cancellationToken = default)
    {
        await syncService.SyncInstallationAsync(installationId, cancellationToken);
        return Accepted(new { installationId, syncedAtUtc = DateTime.UtcNow });
    }

    [HttpPost("reset-and-sync")]
    public async Task<IActionResult> ResetAndSync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.EnsureDeletedAsync(cancellationToken);
        await initialDataSeeder.SeedAsync(cancellationToken);

        var installation = await dbContext.Installations
            .OrderBy(x => x.Name)
            .Select(x => new InstallationListItem(x.Id, x.Name, x.ZaptecInstallationId, x.TimeZoneId))
            .FirstOrDefaultAsync(cancellationToken);

        return Ok(new
        {
            resetAtUtc = DateTime.UtcNow,
            installation
        });
    }
}
