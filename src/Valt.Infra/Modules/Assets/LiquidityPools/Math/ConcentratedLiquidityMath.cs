using System.Numerics;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Math;

/// <summary>
/// Exact Uniswap V3 / V4 concentrated liquidity math using BigInteger.
/// </summary>
internal static class ConcentratedLiquidityMath
{
    public const int MinTick = -887272;
    public const int MaxTick = 887272;

    private static readonly BigInteger Q96 = BigInteger.One << 96;
    private static readonly BigInteger Q128 = BigInteger.One << 128;
    private static readonly BigInteger UInt256Mask = (BigInteger.One << 256) - BigInteger.One;
    private static readonly BigInteger MaxUint256 = (BigInteger.One << 256) - BigInteger.One;

    /// <summary>
    /// Exact port of Uniswap V3 TickMath.getSqrtRatioAtTick(int24 tick) returning sqrt(1.0001^tick) * 2^96.
    /// </summary>
    public static BigInteger GetSqrtRatioAtTick(int tick)
    {
        if (tick < MinTick || tick > MaxTick)
            throw new ArgumentOutOfRangeException(nameof(tick), $"Tick {tick} out of bounds [{MinTick}, {MaxTick}]");

        var absTick = tick < 0 ? (uint)(-tick) : (uint)tick;

        BigInteger ratio = (absTick & 0x1) != 0
            ? BigInteger.Parse("00fffcb933bd6fad37aa2d162d1a594001", System.Globalization.NumberStyles.HexNumber)
            : BigInteger.Parse("0100000000000000000000000000000000", System.Globalization.NumberStyles.HexNumber);

        if ((absTick & 0x2) != 0) ratio = (ratio * BigInteger.Parse("00fff97272373d413259a46990580e213a", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x4) != 0) ratio = (ratio * BigInteger.Parse("00fff2e50f5f656932ef12357cf3c7fdcc", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x8) != 0) ratio = (ratio * BigInteger.Parse("00ffe5caca7e10e4e61c3624eaa0941cd0", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x10) != 0) ratio = (ratio * BigInteger.Parse("00ffcb9843d60f6159c9db58835c926644", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x20) != 0) ratio = (ratio * BigInteger.Parse("00ff973b41fa98c081472e6896dfb254c0", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x40) != 0) ratio = (ratio * BigInteger.Parse("00ff2ea16466c96a3843ec78b326b52861", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x80) != 0) ratio = (ratio * BigInteger.Parse("00fe5dee046a99a2a811c461f1969c3053", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x100) != 0) ratio = (ratio * BigInteger.Parse("00fcbe86c7900a88aedcffc83b479aa3a4", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x200) != 0) ratio = (ratio * BigInteger.Parse("00f987a7253ac413176f2b074cf7815e54", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x400) != 0) ratio = (ratio * BigInteger.Parse("00f3392b0822b70005940c7a398e4b70f3", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x800) != 0) ratio = (ratio * BigInteger.Parse("00e7159475a2c29b7443b29c7fa6e889d9", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x1000) != 0) ratio = (ratio * BigInteger.Parse("00d097f3bdfd2022b8845ad8f792aa5825", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x2000) != 0) ratio = (ratio * BigInteger.Parse("00a9f746462d870fdf8a65dc1f90e061e5", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x4000) != 0) ratio = (ratio * BigInteger.Parse("0070d869a156d2a1b890bb3df62baf32f7", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x8000) != 0) ratio = (ratio * BigInteger.Parse("0031be135f97d08fd981231505542fcfa6", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x10000) != 0) ratio = (ratio * BigInteger.Parse("0009aa508b5b7a84e1c677de54f3e99bc9", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x20000) != 0) ratio = (ratio * BigInteger.Parse("00005d6af8dedb81196699c329225ee604", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x40000) != 0) ratio = (ratio * BigInteger.Parse("0000002216e584f5fa1ea926041bedfe98", System.Globalization.NumberStyles.HexNumber)) >> 128;
        if ((absTick & 0x80000) != 0) ratio = (ratio * BigInteger.Parse("0000000000048a170391f7dc42444e8fa2", System.Globalization.NumberStyles.HexNumber)) >> 128;

        if (tick > 0)
            ratio = MaxUint256 / ratio;

        var remainder = ratio % (BigInteger.One << 32);
        return (ratio >> 32) + (remainder == 0 ? BigInteger.Zero : BigInteger.One);
    }

    public static (BigInteger Amount0, BigInteger Amount1) GetAmountsForLiquidity(
        BigInteger sqrtPriceX96,
        BigInteger sqrtRatioAX96,
        BigInteger sqrtRatioBX96,
        BigInteger liquidity)
    {
        if (liquidity <= 0)
            return (BigInteger.Zero, BigInteger.Zero);

        if (sqrtRatioAX96 > sqrtRatioBX96)
            (sqrtRatioAX96, sqrtRatioBX96) = (sqrtRatioBX96, sqrtRatioAX96);

        if (sqrtPriceX96 <= sqrtRatioAX96)
        {
            var amount0 = GetAmount0ForLiquidity(sqrtRatioAX96, sqrtRatioBX96, liquidity);
            return (amount0, BigInteger.Zero);
        }

        if (sqrtPriceX96 < sqrtRatioBX96)
        {
            var amount0 = GetAmount0ForLiquidity(sqrtPriceX96, sqrtRatioBX96, liquidity);
            var amount1 = GetAmount1ForLiquidity(sqrtRatioAX96, sqrtPriceX96, liquidity);
            return (amount0, amount1);
        }

        var onlyAmount1 = GetAmount1ForLiquidity(sqrtRatioAX96, sqrtRatioBX96, liquidity);
        return (BigInteger.Zero, onlyAmount1);
    }

    private static BigInteger GetAmount0ForLiquidity(BigInteger sqrtRatioAX96, BigInteger sqrtRatioBX96, BigInteger liquidity)
    {
        if (sqrtRatioAX96 > sqrtRatioBX96)
            (sqrtRatioAX96, sqrtRatioBX96) = (sqrtRatioBX96, sqrtRatioAX96);

        return ((liquidity << 96) * (sqrtRatioBX96 - sqrtRatioAX96) / sqrtRatioBX96) / sqrtRatioAX96;
    }

    private static BigInteger GetAmount1ForLiquidity(BigInteger sqrtRatioAX96, BigInteger sqrtRatioBX96, BigInteger liquidity)
    {
        if (sqrtRatioAX96 > sqrtRatioBX96)
            (sqrtRatioAX96, sqrtRatioBX96) = (sqrtRatioBX96, sqrtRatioAX96);

        return liquidity * (sqrtRatioBX96 - sqrtRatioAX96) / Q96;
    }

    /// <summary>
    /// Converts sqrtPriceX96 to human-readable price of token0 in terms of token1, adjusted for decimals.
    /// </summary>
    public static decimal SqrtPriceX96ToPrice(BigInteger sqrtPriceX96, int decimals0, int decimals1)
    {
        if (sqrtPriceX96 <= 0)
            return 0m;

        var sqrtPrice = (double)sqrtPriceX96 / (double)Q96;
        var rawPrice = sqrtPrice * sqrtPrice;
        var decimalAdjustment = System.Math.Pow(10.0, decimals0 - decimals1);
        var adjusted = rawPrice * decimalAdjustment;

        if (double.IsNaN(adjusted) || double.IsInfinity(adjusted) || adjusted > (double)decimal.MaxValue)
            return 0m;

        return (decimal)adjusted;
    }

    public static decimal TickToPrice(int tick, int decimals0, int decimals1)
    {
        var sqrtPriceX96 = GetSqrtRatioAtTick(tick);
        return SqrtPriceX96ToPrice(sqrtPriceX96, decimals0, decimals1);
    }

    public static decimal RawToDecimal(BigInteger rawAmount, int decimals)
    {
        if (rawAmount <= 0)
            return 0m;

        var scale = BigInteger.Pow(10, decimals);
        var whole = BigInteger.DivRem(rawAmount, scale, out var remainder);
        var wholeDec = whole > (BigInteger)decimal.MaxValue ? decimal.MaxValue : (decimal)whole;
        var fracDec = (decimal)remainder / (decimal)scale;
        return wholeDec + fracDec;
    }

    /// <summary>
    /// Computes Uniswap V3 feeGrowthInside using uint256 modular arithmetic.
    /// </summary>
    public static BigInteger ComputeFeeGrowthInside(
        int tickLower,
        int tickUpper,
        int currentTick,
        BigInteger feeGrowthGlobalX128,
        BigInteger feeGrowthOutsideLowerX128,
        BigInteger feeGrowthOutsideUpperX128)
    {
        var feeGrowthBelow = currentTick >= tickLower
            ? feeGrowthOutsideLowerX128
            : SubMod256(feeGrowthGlobalX128, feeGrowthOutsideLowerX128);

        var feeGrowthAbove = currentTick < tickUpper
            ? feeGrowthOutsideUpperX128
            : SubMod256(feeGrowthGlobalX128, feeGrowthOutsideUpperX128);

        return SubMod256(SubMod256(feeGrowthGlobalX128, feeGrowthBelow), feeGrowthAbove);
    }

    /// <summary>
    /// Computes total uncollected fees in raw token units: tokensOwed + (deltaFeeGrowthInside * liquidity / 2^128).
    /// </summary>
    public static BigInteger ComputeUncollectedFees(
        BigInteger liquidity,
        BigInteger feeGrowthInsideX128,
        BigInteger feeGrowthInsideLastX128,
        BigInteger tokensOwed)
    {
        var delta = SubMod256(feeGrowthInsideX128, feeGrowthInsideLastX128);
        var accrued = (delta * liquidity) / Q128;
        return tokensOwed + accrued;
    }

    public static BigInteger SubMod256(BigInteger a, BigInteger b) =>
        (a - b) & UInt256Mask;
}
