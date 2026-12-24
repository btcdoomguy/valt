using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.Commands.CreateLeveragedPosition;

internal sealed class CreateLeveragedPositionHandler : ICommandHandler<CreateLeveragedPositionCommand, CreateLeveragedPositionResult>
{
    private readonly IAssetRepository _assetRepository;
    private readonly IValidator<CreateLeveragedPositionCommand> _validator;

    public CreateLeveragedPositionHandler(
        IAssetRepository assetRepository,
        IValidator<CreateLeveragedPositionCommand> validator)
    {
        _assetRepository = assetRepository;
        _validator = validator;
    }

    public async Task<Result<CreateLeveragedPositionResult>> HandleAsync(
        CreateLeveragedPositionCommand command,
        CancellationToken ct = default)
    {
        if (AssetCommandHelper.Validate(_validator, command) is { } validationError)
            return Result<CreateLeveragedPositionResult>.Failure(validationError);

        var currencyResult = AssetCommandHelper.TryValidateCurrency(command.CurrencyCode);
        if (currencyResult.IsFailure)
            return Result<CreateLeveragedPositionResult>.Failure(currencyResult.Error!);

        var assetName = new AssetName(command.Name);
        var priceSource = (AssetPriceSource)command.PriceSource;
        var inputMode = (LeveragedPositionInputMode)command.InputMode;
        var collateralAssetType = (LeveragedPositionCollateralAssetType)command.CollateralAssetType;

        var collateral = command.Collateral;
        var leverage = command.Leverage;

        if (collateralAssetType == LeveragedPositionCollateralAssetType.Fiat
            && inputMode == LeveragedPositionInputMode.ExactPosition
            && command.PositionSize.HasValue && command.PositionSize.Value > 0
            && command.Leverage > 0)
        {
            collateral = command.PositionSize.Value * command.EntryPrice / command.Leverage;
        }
        else if (collateralAssetType == LeveragedPositionCollateralAssetType.Btc)
        {
            var notionalBtcEntry = command.ContractCount * command.ContractSizeUsd / command.EntryPrice;
            leverage = notionalBtcEntry / command.Collateral;
        }

        var details = new LeveragedPositionDetails(
            collateral: collateral,
            entryPrice: command.EntryPrice,
            leverage: leverage,
            liquidationPrice: command.LiquidationPrice,
            currentPrice: command.CurrentPrice,
            currencyCode: command.CurrencyCode,
            symbol: command.Symbol,
            priceSource: priceSource,
            isLong: command.IsLong,
            inputMode: inputMode,
            collateralAssetType: collateralAssetType,
            contractCount: command.ContractCount,
            contractSizeUsd: command.ContractSizeUsd);

        var icon = AssetCommandHelper.ResolveIcon(command.Icon);

        var asset = Asset.New(
            assetName,
            details,
            icon,
            command.IncludeInNetWorth,
            command.Visible);

        await _assetRepository.SaveAsync(asset);

        return Result<CreateLeveragedPositionResult>.Success(
            new CreateLeveragedPositionResult(asset.Id.Value));
    }
}
