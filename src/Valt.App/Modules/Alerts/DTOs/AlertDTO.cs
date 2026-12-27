namespace Valt.App.Modules.Alerts.DTOs;

public sealed record AlertDTO
{
    public required string AlertKey { get; init; }
    public required string Fingerprint { get; init; }
    public required AlertCategory Category { get; init; }
    public required AlertSeverity Severity { get; init; }
    public required string Title { get; init; }
    public required string Message { get; init; }
    public required string SafeModeMessage { get; init; }
    public required string TargetTab { get; init; }
    public required string TargetEntityId { get; init; }
    public bool IsSnoozed { get; init; }
    public DateTime? SnoozedUntil { get; init; }
    public bool IsDismissed { get; init; }
    public AlertKind Kind { get; init; }
    public string? SubjectName { get; init; }
    public decimal? MetricValue { get; init; }
    public DateOnly? ReferenceDate { get; init; }
    public int? DaysCount { get; init; }
    public string? CurrencyCode { get; init; }
    public AlertGoalKind GoalKind { get; init; }
}
