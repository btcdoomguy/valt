using System.Numerics;
using Valt.Infra.Modules.Assets.LiquidityPools.Math;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class ConcentratedLiquidityMathTests
{
    [Test]
    public void TickZero_ProducesExactQ96SqrtPriceAndUnitPrice()
    {
        var sqrtPriceX96 = ConcentratedLiquidityMath.GetSqrtRatioAtTick(0);
        Assert.That(sqrtPriceX96, Is.EqualTo(BigInteger.One << 96));

        var price = ConcentratedLiquidityMath.TickToPrice(0, 18, 18);
        Assert.That(price, Is.EqualTo(1m));
    }

    [Test]
    public void GetAmountsForLiquidity_BelowInAndAboveRange()
    {
        // cbBTC (8 decimals) / USDC (6 decimals)
        var sqrtA = ConcentratedLiquidityMath.GetSqrtRatioAtTick(60000);
        var sqrtMid = ConcentratedLiquidityMath.GetSqrtRatioAtTick(65000);
        var sqrtB = ConcentratedLiquidityMath.GetSqrtRatioAtTick(70000);
        var liquidity = new BigInteger(1_000_000_000_000L);

        // Below range -> 100% token0, 0 token1
        var below = ConcentratedLiquidityMath.GetAmountsForLiquidity(
            ConcentratedLiquidityMath.GetSqrtRatioAtTick(55000), sqrtA, sqrtB, liquidity);
        Assert.That(below.Amount0, Is.GreaterThan(BigInteger.Zero));
        Assert.That(below.Amount1, Is.EqualTo(BigInteger.Zero));

        // In range -> both > 0
        var inside = ConcentratedLiquidityMath.GetAmountsForLiquidity(sqrtMid, sqrtA, sqrtB, liquidity);
        Assert.That(inside.Amount0, Is.GreaterThan(BigInteger.Zero));
        Assert.That(inside.Amount1, Is.GreaterThan(BigInteger.Zero));

        // Above range -> 0 token0, 100% token1
        var above = ConcentratedLiquidityMath.GetAmountsForLiquidity(
            ConcentratedLiquidityMath.GetSqrtRatioAtTick(75000), sqrtA, sqrtB, liquidity);
        Assert.That(above.Amount0, Is.EqualTo(BigInteger.Zero));
        Assert.That(above.Amount1, Is.GreaterThan(BigInteger.Zero));
    }

    [Test]
    public void ComputeUncollectedFees_HandlesUint256WrapAroundAndTokensOwed()
    {
        var q128 = BigInteger.One << 128;
        var uint256Mod = BigInteger.One << 256;

        // feeGrowthInsideLast near 2^256 - 2*Q128, feeGrowthInside wrapped to 3*Q128 -> delta = 5*Q128
        var last = uint256Mod - (2 * q128);
        var current = 3 * q128;
        var liquidity = new BigInteger(1000);
        var tokensOwed = new BigInteger(250);

        var totalFees = ConcentratedLiquidityMath.ComputeUncollectedFees(liquidity, current, last, tokensOwed);
        // accrued = (5 * Q128 * 1000) / Q128 = 5000; total = 5000 + 250 = 5250
        Assert.That(totalFees, Is.EqualTo(new BigInteger(5250)));
    }

    [Test]
    public void RawToDecimal_Converts8And6DecimalsAccurately()
    {
        Assert.That(ConcentratedLiquidityMath.RawToDecimal(new BigInteger(12_345_678), 8), Is.EqualTo(0.12345678m));
        Assert.That(ConcentratedLiquidityMath.RawToDecimal(new BigInteger(1_850_500_000), 6), Is.EqualTo(1850.5m));
    }
}
