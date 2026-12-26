using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.App.Modules.Alerts.Contracts;
using Valt.App.Modules.Alerts.DTOs;
using Valt.Core.Kernel.Abstractions.Time;

namespace Valt.App.Modules.Alerts.Commands.SnoozeAlert;

internal sealed class SnoozeAlertHandler : ICommandHandler<SnoozeAlertCommand, Unit>
{
    private readonly IValidator<SnoozeAlertCommand> _validator;
    private readonly IAlertAcknowledgementRepository _repository;
    private readonly IClock _clock;

    public SnoozeAlertHandler(
        IValidator<SnoozeAlertCommand> validator,
        IAlertAcknowledgementRepository repository,
        IClock clock)
    {
        _validator = validator;
        _repository = repository;
        _clock = clock;
    }

    public async Task<Result<Unit>> HandleAsync(SnoozeAlertCommand command, CancellationToken ct = default)
    {
        var validation = _validator.Validate(command);
        if (!validation.IsValid)
            return Result<Unit>.Failure(new Error("VALIDATION_FAILED", "Validation failed", validation.Errors));

        var utcNow = _clock.GetCurrentDateTimeUtc();
        var acknowledgement = new AlertAcknowledgementDTO
        {
            AlertKey = command.AlertKey,
            Fingerprint = command.Fingerprint,
            SnoozedUntilUtc = utcNow.AddHours(command.Hours),
            IsDismissed = false,
            UpdatedAtUtc = utcNow
        };

        await _repository.UpsertAsync(acknowledgement);

        return Result<Unit>.Success(Unit.Value);
    }
}
