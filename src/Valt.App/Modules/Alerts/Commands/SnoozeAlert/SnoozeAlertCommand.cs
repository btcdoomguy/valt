using Valt.App.Kernel.Commands;

namespace Valt.App.Modules.Alerts.Commands.SnoozeAlert;

public sealed record SnoozeAlertCommand : ICommand
{
    public required string AlertKey { get; init; }
    public required string Fingerprint { get; init; }
    public int Hours { get; init; } = 24;
}
