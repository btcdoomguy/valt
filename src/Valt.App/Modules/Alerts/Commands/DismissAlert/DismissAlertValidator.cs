using Valt.App.Kernel.Validation;

namespace Valt.App.Modules.Alerts.Commands.DismissAlert;

public sealed class DismissAlertValidator : IValidator<DismissAlertCommand>
{
    public ValidationResult Validate(DismissAlertCommand instance)
    {
        var builder = new ValidationResultBuilder();

        if (string.IsNullOrWhiteSpace(instance.AlertKey))
            builder.AddError(nameof(instance.AlertKey), "Alert key is required.");

        if (string.IsNullOrWhiteSpace(instance.Fingerprint))
            builder.AddError(nameof(instance.Fingerprint), "Fingerprint is required.");

        return builder.Build();
    }
}
