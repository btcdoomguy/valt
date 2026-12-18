using System.Numerics;
using Microsoft.Extensions.Logging;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Math;
using Valt.Infra.Modules.Assets.LiquidityPools.Providers;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Infra.Modules.Assets.LiquidityPools;

internal sealed class LiquidityPoolStateFetcher : ILiquidityPoolStateFetcher
{
    private readonly IReadOnlyDictionary<LiquidityPoolProtocol, ILiquidityPoolProvider> _providers;
    private readonly Erc20MetadataCache _metadataCache;
    private readonly TokenUsdPriceResolver _priceResolver;
    private readonly ILogger<LiquidityPoolStateFetcher> _logger;

    public LiquidityPoolStateFetcher(
        IEnumerable<ILiquidityPoolProvider> providers,
        Erc20MetadataCache metadataCache,
        TokenUsdPriceResolver priceResolver,
        ILogger<LiquidityPoolStateFetcher> logger)
    {
        _providers = providers.ToDictionary(p => p.Protocol);
        _metadataCache = metadataCache;
        _priceResolver = priceResolver;
        _logger = logger;
    }

    public async Task<LiquidityPoolSnapshotDTO?> FetchPositionStateAsync(
        LiquidityPoolNetwork network,
        LiquidityPoolProtocol protocol,
        string positionTokenId,
        string? customRpcUrl = null,
        CancellationToken ct = default)
    {
        if (!ChainRegistry.IsSupported(protocol, network))
        {
            _logger.LogWarning("[LiquidityPoolStateFetcher] {Protocol} is not supported on {Network}", protocol, network);
            return null;
        }

        if (!_providers.TryGetValue(protocol, out var provider))
            return null;

        var raw = await provider.FetchRawPositionAsync(network, positionTokenId, customRpcUrl, ct);
        if (raw is null)
            return null;

        var meta0Task = _metadataCache.GetMetadataAsync(network, raw.Token0Address, customRpcUrl, ct);
        var meta1Task = _metadataCache.GetMetadataAsync(network, raw.Token1Address, customRpcUrl, ct);
        await Task.WhenAll(meta0Task, meta1Task);

        var meta0 = meta0Task.Result;
        var meta1 = meta1Task.Result;

        var sqrtRatioA = ConcentratedLiquidityMath.GetSqrtRatioAtTick(raw.TickLower);
        var sqrtRatioB = ConcentratedLiquidityMath.GetSqrtRatioAtTick(raw.TickUpper);
        var (amount0Raw, amount1Raw) = ConcentratedLiquidityMath.GetAmountsForLiquidity(
            raw.SqrtPriceX96, sqrtRatioA, sqrtRatioB, raw.Liquidity);

        var token0Amount = ConcentratedLiquidityMath.RawToDecimal(amount0Raw, meta0.Decimals);
        var token1Amount = ConcentratedLiquidityMath.RawToDecimal(amount1Raw, meta1.Decimals);
        var fees0 = ConcentratedLiquidityMath.RawToDecimal(raw.UncollectedFees0Raw, meta0.Decimals);
        var fees1 = ConcentratedLiquidityMath.RawToDecimal(raw.UncollectedFees1Raw, meta1.Decimals);

        var priceLower = ConcentratedLiquidityMath.TickToPrice(raw.TickLower, meta0.Decimals, meta1.Decimals);
        var priceUpper = ConcentratedLiquidityMath.TickToPrice(raw.TickUpper, meta0.Decimals, meta1.Decimals);
        var currentPrice = ConcentratedLiquidityMath.SqrtPriceX96ToPrice(raw.SqrtPriceX96, meta0.Decimals, meta1.Decimals);

        // If Token0 is a USD stablecoin and Token1 is not, invert display so prices read as USD per volatile asset
        var invertPriceDisplay = TokenUsdPriceResolver.IsUsdStablecoin(meta0.Symbol) &&
                                 !TokenUsdPriceResolver.IsUsdStablecoin(meta1.Symbol);

        var (token0PriceUsd, token1PriceUsd) = await _priceResolver.ResolvePricesAsync(
            network,
            meta0.Symbol,
            raw.Token0Address,
            meta1.Symbol,
            raw.Token1Address,
            currentPrice,
            ct);

        var positionValueUsd = System.Math.Round(token0Amount * token0PriceUsd + token1Amount * token1PriceUsd, 2);
        var uncollectedFeesUsd = System.Math.Round(fees0 * token0PriceUsd + fees1 * token1PriceUsd, 2);

        var rangeStatus = raw.Liquidity == BigInteger.Zero
            ? LiquidityPoolRangeStatus.Closed
            : raw.CurrentTick < raw.TickLower
                ? LiquidityPoolRangeStatus.BelowRange
                : raw.CurrentTick >= raw.TickUpper
                    ? LiquidityPoolRangeStatus.AboveRange
                    : LiquidityPoolRangeStatus.InRange;

        var feePercent = raw.FeeTierBps / 10000m;
        var pairLabel = invertPriceDisplay
            ? $"{meta1.Symbol}/{meta0.Symbol}"
            : $"{meta0.Symbol}/{meta1.Symbol}";
        var suggestedName = $"{pairLabel} {feePercent:0.##}% ({network})";

        return new LiquidityPoolSnapshotDTO
        {
            Protocol = protocol,
            Network = network,
            PositionTokenId = positionTokenId.Trim(),
            Token0Symbol = meta0.Symbol,
            Token1Symbol = meta1.Symbol,
            Token0Address = raw.Token0Address,
            Token1Address = raw.Token1Address,
            Token0Decimals = meta0.Decimals,
            Token1Decimals = meta1.Decimals,
            FeeTierBps = raw.FeeTierBps,
            TickLower = raw.TickLower,
            TickUpper = raw.TickUpper,
            CurrentTick = raw.CurrentTick,
            PriceLower = priceLower,
            PriceUpper = priceUpper,
            CurrentPrice = currentPrice,
            InvertPriceDisplay = invertPriceDisplay,
            LiquidityRaw = raw.Liquidity.ToString(),
            Token0Amount = token0Amount,
            Token1Amount = token1Amount,
            UncollectedFees0 = fees0,
            UncollectedFees1 = fees1,
            Token0PriceUsd = token0PriceUsd,
            Token1PriceUsd = token1PriceUsd,
            PositionValueUsd = positionValueUsd,
            UncollectedFeesUsd = uncollectedFeesUsd,
            RangeStatus = rangeStatus,
            SuggestedName = suggestedName
        };
    }
}
