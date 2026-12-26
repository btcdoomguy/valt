using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Modules.Alerts.Contracts;

namespace Valt.App.Modules.Alerts.Commands.ResetDismissedAlerts;

internal sealed class ResetDismissedAlertsHandler : ICommandHandler<ResetDismissedAlertsCommand, Unit>
{
    private readonly IAlertAcknowledgementRepository _repository;

    public ResetDismissedAlertsHandler(IAlertAcknowledgementRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<Unit>> HandleAsync(ResetDismissedAlertsCommand command, CancellationToken ct = default)
    {
        await _repository.ClearDismissedAsync();
        return Result<Unit>.Success(Unit.Value);
    }
}
