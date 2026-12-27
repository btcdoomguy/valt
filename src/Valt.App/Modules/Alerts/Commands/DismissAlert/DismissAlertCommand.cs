using Valt.App.Kernel.Commands;

namespace Valt.App.Modules.Alerts.Commands.DismissAlert;

public sealed record DismissAlertCommand : ICommand
{
    public required string AlertKey { get; init; }
    public required string Fingerprint { get; init; }
}
