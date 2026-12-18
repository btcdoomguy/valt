using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.App.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Contracts;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.Commands.RefreshLiquidityPool;

internal sealed class RefreshLiquidityPoolHandler : ICommandHandler<RefreshLiquidityPoolCommand, Unit>
{
    private readonly IAssetRepository _assetRepository;
    private readonly ILiquidityPoolStateFetcher _stateFetcher;

    public RefreshLiquidityPoolHandler(
        IAssetRepository assetRepository,
        ILiquidityPoolStateFetcher stateFetcher)
    {
        _assetRepository = assetRepository;
        _stateFetcher = stateFetcher;
    }

    public async Task<Result<Unit>> HandleAsync(
        RefreshLiquidityPoolCommand command,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.AssetId))
            return Result<Unit>.Failure("VALIDATION_FAILED", "Asset ID is required.");

        var asset = await _assetRepository.GetByIdAsync(new AssetId(command.AssetId));
        if (asset is null)
            return Result<Unit>.NotFound("Asset", command.AssetId);

        if (asset.Details is not LiquidityPoolDetails lp)
            return Result<Unit>.Failure("INVALID_ASSET_TYPE", "Asset is not a Liquidity Pool position.");

        var snapshot = await _stateFetcher.FetchPositionStateAsync(
            lp.Network,
            lp.Protocol,
            lp.PositionTokenId,
            lp.CustomRpcUrl,
            ct);

        if (snapshot is null)
            return Result<Unit>.Failure("POOL_FETCH_FAILED", $"Failed to refresh {lp.Protocol} position #{lp.PositionTokenId} on {lp.Network}.");

        var updated = lp.WithUpdatedPoolState(
            snapshot.Token0Symbol,
            snapshot.Token1Symbol,
            snapshot.Token0Address,
            snapshot.Token1Address,
            snapshot.Token0Decimals,
            snapshot.Token1Decimals,
            snapshot.FeeTierBps,
            snapshot.TickLower,
            snapshot.TickUpper,
            snapshot.CurrentTick,
            snapshot.PriceLower,
            snapshot.PriceUpper,
            snapshot.CurrentPrice,
            snapshot.InvertPriceDisplay,
            snapshot.LiquidityRaw,
            snapshot.Token0Amount,
            snapshot.Token1Amount,
            snapshot.UncollectedFees0,
            snapshot.UncollectedFees1,
            snapshot.Token0PriceUsd,
            snapshot.Token1PriceUsd);

        asset.UpdateLiquidityPoolState(updated);
        await _assetRepository.SaveAsync(asset);

        return Result<Unit>.Success(Unit.Value);
    }
}
