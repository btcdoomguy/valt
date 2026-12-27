namespace Valt.App.Modules.Alerts.DTOs;

public sealed record AlertAcknowledgementDTO
{
    public required string AlertKey { get; init; }
    public required string Fingerprint { get; init; }
    public DateTime? SnoozedUntilUtc { get; init; }
    public bool IsDismissed { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
}
