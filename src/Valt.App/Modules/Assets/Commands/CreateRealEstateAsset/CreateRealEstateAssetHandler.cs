using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.Commands.CreateRealEstateAsset;

internal sealed class CreateRealEstateAssetHandler : ICommandHandler<CreateRealEstateAssetCommand, CreateRealEstateAssetResult>
{
    private readonly IAssetRepository _assetRepository;
    private readonly IValidator<CreateRealEstateAssetCommand> _validator;

    public CreateRealEstateAssetHandler(
        IAssetRepository assetRepository,
        IValidator<CreateRealEstateAssetCommand> validator)
    {
        _assetRepository = assetRepository;
        _validator = validator;
    }

    public async Task<Result<CreateRealEstateAssetResult>> HandleAsync(
        CreateRealEstateAssetCommand command,
        CancellationToken ct = default)
    {
        if (AssetCommandHelper.Validate(_validator, command) is { } validationError)
            return Result<CreateRealEstateAssetResult>.Failure(validationError);

        var currencyResult = AssetCommandHelper.TryValidateCurrency(command.CurrencyCode);
        if (currencyResult.IsFailure)
            return Result<CreateRealEstateAssetResult>.Failure(currencyResult.Error!);

        var assetName = new AssetName(command.Name);

        var details = new RealEstateAssetDetails(
            currentValue: command.CurrentValue,
            currencyCode: command.CurrencyCode,
            address: command.Address,
            monthlyRentalIncome: command.MonthlyRentalIncome,
            acquisitionDate: command.AcquisitionDate,
            acquisitionPrice: command.AcquisitionPrice);

        var icon = AssetCommandHelper.ResolveIcon(command.Icon);

        var asset = Asset.New(
            assetName,
            details,
            icon,
            command.IncludeInNetWorth,
            command.Visible);

        await _assetRepository.SaveAsync(asset);

        return Result<CreateRealEstateAssetResult>.Success(
            new CreateRealEstateAssetResult(asset.Id.Value));
    }
}
