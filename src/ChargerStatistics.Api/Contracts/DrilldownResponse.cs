namespace ChargerStatistics.Api.Contracts;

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
