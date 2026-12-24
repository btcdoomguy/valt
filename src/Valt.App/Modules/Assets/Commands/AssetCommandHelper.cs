using Valt.App.Kernel;
using Valt.App.Kernel.Validation;
using Valt.Core.Common;
using Valt.Core.Common.Exceptions;
using Valt.Core.Modules.Assets;

namespace Valt.App.Modules.Assets.Commands;

internal static class AssetCommandHelper
{
    public static Error? Validate<TCommand>(IValidator<TCommand> validator, TCommand command)
    {
        var validation = validator.Validate(command);
        return validation.IsValid
            ? null
            : new Error("VALIDATION_FAILED", "Validation failed", validation.Errors);
    }

    public static Result<FiatCurrency> TryValidateCurrency(string currencyCode)
    {
        try
        {
            return Result<FiatCurrency>.Success(FiatCurrency.GetFromCode(currencyCode));
        }
        catch (InvalidCurrencyCodeException)
        {
            return Result<FiatCurrency>.Failure(
                "INVALID_CURRENCY",
                $"Invalid currency code: {currencyCode}");
        }
    }

    public static Icon ResolveIcon(string? iconId, Icon? fallback = null) =>
        string.IsNullOrWhiteSpace(iconId)
            ? fallback ?? Icon.Empty
            : Icon.RestoreFromId(iconId);

    public static AssetGroupId? ParseGroupId(string? groupId) =>
        string.IsNullOrWhiteSpace(groupId) ? null : new AssetGroupId(groupId);
}
