using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Validation;
using Valt.App.Modules.Assets.Contracts;
using Valt.Core.Common;
using Valt.Core.Common.Exceptions;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.Commands.CreateLiquidityPool;

internal sealed class CreateLiquidityPoolHandler : ICommandHandler<CreateLiquidityPoolCommand, string>
{
    private readonly IAssetRepository _assetRepository;
    private readonly ILiquidityPoolStateFetcher _stateFetcher;
    private readonly IValidator<CreateLiquidityPoolCommand> _validator;

    public CreateLiquidityPoolHandler(
        IAssetRepository assetRepository,
        ILiquidityPoolStateFetcher stateFetcher,
        IValidator<CreateLiquidityPoolCommand> validator)
    {
        _assetRepository = assetRepository;
        _stateFetcher = stateFetcher;
        _validator = validator;
    }

    public async Task<Result<string>> HandleAsync(
        CreateLiquidityPoolCommand command,
        CancellationToken ct = default)
    {
        var validation = _validator.Validate(command);
        if (!validation.IsValid)
            return Result<string>.Failure(new Error("VALIDATION_FAILED", "Validation failed", validation.Errors));

        try
        {
            FiatCurrency.GetFromCode(command.CurrencyCode);
        }
        catch (InvalidCurrencyCodeException)
        {
            return Result<string>.Failure("INVALID_CURRENCY", $"Invalid currency code: {command.CurrencyCode}");
        }

        var snapshot = command.Snapshot ?? await _stateFetcher.FetchPositionStateAsync(
            command.Network,
            command.Protocol,
            command.PositionTokenId.Trim(),
            command.CustomRpcUrl,
            ct);

        if (snapshot is null)
        {
            return Result<string>.Failure(
                "POOL_FETCH_FAILED",
                $"Could not fetch {command.Protocol} position #{command.PositionTokenId} on {command.Network}.");
        }

        var details = new LiquidityPoolDetails(
            protocol: command.Protocol,
            network: command.Network,
            positionTokenId: command.PositionTokenId.Trim(),
            currencyCode: command.CurrencyCode,
            includeUncollectedFeesInValue: command.IncludeUncollectedFeesInValue,
            customRpcUrl: command.CustomRpcUrl,
            initialDepositValue: command.InitialDepositValue,
            initialToken0Amount: command.InitialToken0Amount,
            initialToken1Amount: command.InitialToken1Amount,
            openedDate: command.OpenedDate,
            realizedFeesValue: command.RealizedFeesValue,
            token0Symbol: snapshot.Token0Symbol,
            token1Symbol: snapshot.Token1Symbol,
            token0Address: snapshot.Token0Address,
            token1Address: snapshot.Token1Address,
            token0Decimals: snapshot.Token0Decimals,
            token1Decimals: snapshot.Token1Decimals,
            feeTierBps: snapshot.FeeTierBps,
            tickLower: snapshot.TickLower,
            tickUpper: snapshot.TickUpper,
            currentTick: snapshot.CurrentTick,
            priceLower: snapshot.PriceLower,
            priceUpper: snapshot.PriceUpper,
            currentPrice: snapshot.CurrentPrice,
            invertPriceDisplay: snapshot.InvertPriceDisplay,
            liquidityRaw: snapshot.LiquidityRaw,
            token0Amount: snapshot.Token0Amount,
            token1Amount: snapshot.Token1Amount,
            uncollectedFees0: snapshot.UncollectedFees0,
            uncollectedFees1: snapshot.UncollectedFees1,
            token0PriceUsd: snapshot.Token0PriceUsd,
            token1PriceUsd: snapshot.Token1PriceUsd);

        var icon = string.IsNullOrWhiteSpace(command.Icon)
            ? Icon.RestoreFromId(string.Empty)
            : Icon.RestoreFromId(command.Icon);

        var groupId = string.IsNullOrWhiteSpace(command.GroupId)
            ? null
            : new AssetGroupId(command.GroupId);

        var asset = Asset.New(
            new AssetName(command.Name),
            details,
            icon,
            command.IncludeInNetWorth,
            command.Visible,
            displayOrder: 0,
            groupId: groupId);

        await _assetRepository.SaveAsync(asset);

        return Result<string>.Success(asset.Id.Value);
    }
}
