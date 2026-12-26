using Valt.App.Kernel.Validation;

namespace Valt.App.Modules.Alerts.Commands.SnoozeAlert;

public sealed class SnoozeAlertValidator : IValidator<SnoozeAlertCommand>
{
    public ValidationResult Validate(SnoozeAlertCommand instance)
    {
        var builder = new ValidationResultBuilder();

        if (string.IsNullOrWhiteSpace(instance.AlertKey))
            builder.AddError(nameof(instance.AlertKey), "Alert key is required.");

        if (string.IsNullOrWhiteSpace(instance.Fingerprint))
            builder.AddError(nameof(instance.Fingerprint), "Fingerprint is required.");

        if (instance.Hours <= 0)
            builder.AddError(nameof(instance.Hours), "Snooze duration must be greater than zero hours.");

        return builder.Build();
    }
}
