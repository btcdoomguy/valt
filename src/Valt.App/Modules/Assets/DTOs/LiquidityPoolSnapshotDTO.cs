using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Details;

namespace Valt.App.Modules.Assets.DTOs;

public sealed record LiquidityPoolSnapshotDTO
{
    public required LiquidityPoolProtocol Protocol { get; init; }
    public required LiquidityPoolNetwork Network { get; init; }
    public required string PositionTokenId { get; init; }
    public required string Token0Symbol { get; init; }
    public required string Token1Symbol { get; init; }
    public required string Token0Address { get; init; }
    public required string Token1Address { get; init; }
    public required int Token0Decimals { get; init; }
    public required int Token1Decimals { get; init; }
    public required int FeeTierBps { get; init; }
    public required int TickLower { get; init; }
    public required int TickUpper { get; init; }
    public required int CurrentTick { get; init; }
    public required decimal PriceLower { get; init; }
    public required decimal PriceUpper { get; init; }
    public required decimal CurrentPrice { get; init; }
    public required bool InvertPriceDisplay { get; init; }
    public required string LiquidityRaw { get; init; }
    public required decimal Token0Amount { get; init; }
    public required decimal Token1Amount { get; init; }
    public required decimal UncollectedFees0 { get; init; }
    public required decimal UncollectedFees1 { get; init; }
    public required decimal Token0PriceUsd { get; init; }
    public required decimal Token1PriceUsd { get; init; }
    public required decimal PositionValueUsd { get; init; }
    public required decimal UncollectedFeesUsd { get; init; }
    public required LiquidityPoolRangeStatus RangeStatus { get; init; }
    public required string SuggestedName { get; init; }

    public LiquidityPoolDetails ApplyTo(LiquidityPoolDetails lp) =>
        lp.WithUpdatedPoolState(
            Token0Symbol,
            Token1Symbol,
            Token0Address,
            Token1Address,
            Token0Decimals,
            Token1Decimals,
            FeeTierBps,
            TickLower,
            TickUpper,
            CurrentTick,
            PriceLower,
            PriceUpper,
            CurrentPrice,
            InvertPriceDisplay,
            LiquidityRaw,
            Token0Amount,
            Token1Amount,
            UncollectedFees0,
            UncollectedFees1,
            Token0PriceUsd,
            Token1PriceUsd);
}
