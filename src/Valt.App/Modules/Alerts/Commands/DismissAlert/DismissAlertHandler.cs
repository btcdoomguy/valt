using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.App.Modules.Alerts.Contracts;
using Valt.App.Modules.Alerts.DTOs;
using Valt.Core.Kernel.Abstractions.Time;

namespace Valt.App.Modules.Alerts.Commands.DismissAlert;

internal sealed class DismissAlertHandler : ICommandHandler<DismissAlertCommand, Unit>
{
    private readonly IValidator<DismissAlertCommand> _validator;
    private readonly IAlertAcknowledgementRepository _repository;
    private readonly IClock _clock;

    public DismissAlertHandler(
        IValidator<DismissAlertCommand> validator,
        IAlertAcknowledgementRepository repository,
        IClock clock)
    {
        _validator = validator;
        _repository = repository;
        _clock = clock;
    }

    public async Task<Result<Unit>> HandleAsync(DismissAlertCommand command, CancellationToken ct = default)
    {
        var validation = _validator.Validate(command);
        if (!validation.IsValid)
            return Result<Unit>.Failure(new Error("VALIDATION_FAILED", "Validation failed", validation.Errors));

        var utcNow = _clock.GetCurrentDateTimeUtc();
        var acknowledgement = new AlertAcknowledgementDTO
        {
            AlertKey = command.AlertKey,
            Fingerprint = command.Fingerprint,
            SnoozedUntilUtc = null,
            IsDismissed = true,
            UpdatedAtUtc = utcNow
        };

        await _repository.UpsertAsync(acknowledgement);

        return Result<Unit>.Success(Unit.Value);
    }
}
