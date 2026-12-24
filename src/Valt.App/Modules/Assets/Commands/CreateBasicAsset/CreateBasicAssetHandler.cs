using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.Commands.CreateBasicAsset;

internal sealed class CreateBasicAssetHandler : ICommandHandler<CreateBasicAssetCommand, CreateBasicAssetResult>
{
    private readonly IAssetRepository _assetRepository;
    private readonly IValidator<CreateBasicAssetCommand> _validator;

    public CreateBasicAssetHandler(
        IAssetRepository assetRepository,
        IValidator<CreateBasicAssetCommand> validator)
    {
        _assetRepository = assetRepository;
        _validator = validator;
    }

    public async Task<Result<CreateBasicAssetResult>> HandleAsync(
        CreateBasicAssetCommand command,
        CancellationToken ct = default)
    {
        if (AssetCommandHelper.Validate(_validator, command) is { } validationError)
            return Result<CreateBasicAssetResult>.Failure(validationError);

        var currencyResult = AssetCommandHelper.TryValidateCurrency(command.CurrencyCode);
        if (currencyResult.IsFailure)
            return Result<CreateBasicAssetResult>.Failure(currencyResult.Error!);

        var assetName = new AssetName(command.Name);
        var assetType = (AssetTypes)command.AssetType;
        var priceSource = (AssetPriceSource)command.PriceSource;

        var details = new BasicAssetDetails(
            assetType: assetType,
            quantity: command.Quantity,
            symbol: command.Symbol,
            priceSource: priceSource,
            currentPrice: command.CurrentPrice,
            currencyCode: command.CurrencyCode,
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

        return Result<CreateBasicAssetResult>.Success(
            new CreateBasicAssetResult(asset.Id.Value));
    }
}
