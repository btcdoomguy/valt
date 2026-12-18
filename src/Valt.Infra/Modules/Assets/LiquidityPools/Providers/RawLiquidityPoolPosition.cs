using System.Numerics;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Providers;

internal sealed record RawLiquidityPoolPosition(
    string Token0Address,
    string Token1Address,
    int FeeTierBps,
    int TickLower,
    int TickUpper,
    int CurrentTick,
    BigInteger SqrtPriceX96,
    BigInteger Liquidity,
    BigInteger UncollectedFees0Raw,
    BigInteger UncollectedFees1Raw);
