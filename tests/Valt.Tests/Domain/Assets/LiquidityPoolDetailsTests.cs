using Valt.Core.Common;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Details;
using Valt.Core.Modules.Assets.Events;
using Valt.Infra.Modules.Assets;

namespace Valt.Tests.Domain.Assets;

[TestFixture]
public class LiquidityPoolDetailsTests
{
    private static LiquidityPoolDetails CreateSampleCbBtcUsdc(
        bool includeUncollectedFeesInValue = true,
        int currentTick = 112000,
        string liquidityRaw = "500000000000",
        decimal? initialDepositValue = 5000m,
        decimal? initialToken0Amount = 0.03m,
        decimal? initialToken1Amount = 2500m,
        DateOnly? openedDate = null,
        decimal realizedFeesValue = 0m,
        bool invertPriceDisplay = false)
    {
        return new LiquidityPoolDetails(
            protocol: LiquidityPoolProtocol.UniswapV3,
            network: LiquidityPoolNetwork.Base,
            positionTokenId: "1234567",
            currencyCode: "USD",
            includeUncollectedFeesInValue: includeUncollectedFeesInValue,
            customRpcUrl: "https://mainnet.base.org",
            initialDepositValue: initialDepositValue,
            initialToken0Amount: initialToken0Amount,
            initialToken1Amount: initialToken1Amount,
            openedDate: openedDate ?? new DateOnly(2026, 1, 1),
            realizedFeesValue: realizedFeesValue,
            token0Symbol: "cbBTC",
            token1Symbol: "USDC",
            token0Address: "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf",
            token1Address: "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913",
            token0Decimals: 8,
            token1Decimals: 6,
            feeTierBps: 500,
            tickLower: 110000,
            tickUpper: 115000,
            currentTick: currentTick,
            priceLower: 70000m,
            priceUpper: 90000m,
            currentPrice: 80000m,
            invertPriceDisplay: invertPriceDisplay,
            liquidityRaw: liquidityRaw,
            token0Amount: 0.04m,
            token1Amount: 1800m,
            uncollectedFees0: 0.0005m,
            uncollectedFees1: 60m,
            token0PriceUsd: 80000m,
            token1PriceUsd: 1m);
    }

    [Test]
    public void CalculateCurrentValue_HonorsIncludeUncollectedFeesInValueToggle()
    {
        var withFees = CreateSampleCbBtcUsdc(includeUncollectedFeesInValue: true);
        var withoutFees = CreateSampleCbBtcUsdc(includeUncollectedFeesInValue: false);

        // PositionValue = 0.04 * 80000 + 1800 * 1 = 3200 + 1800 = 5000
        // UncollectedFeesValue = 0.0005 * 80000 + 60 * 1 = 40 + 60 = 100
        Assert.That(withFees.PositionValue, Is.EqualTo(5000m));
        Assert.That(withFees.UncollectedFeesValue, Is.EqualTo(100m));
        Assert.That(withFees.CalculateCurrentValue(80000m), Is.EqualTo(5100m));
        Assert.That(withoutFees.CalculateCurrentValue(80000m), Is.EqualTo(5000m));
    }

    [TestCase(112000, "500000", LiquidityPoolRangeStatus.InRange)]
    [TestCase(109999, "500000", LiquidityPoolRangeStatus.BelowRange)]
    [TestCase(115000, "500000", LiquidityPoolRangeStatus.AboveRange)]
    [TestCase(112000, "0", LiquidityPoolRangeStatus.Closed)]
    public void RangeStatus_ReflectsTickAndLiquidity(int currentTick, string liquidityRaw, LiquidityPoolRangeStatus expected)
    {
        var details = CreateSampleCbBtcUsdc(currentTick: currentTick, liquidityRaw: liquidityRaw);
        Assert.That(details.RangeStatus, Is.EqualTo(expected));
    }

    [Test]
    public void RangePositionPercent_ClampsBetweenZeroAndHundred()
    {
        var mid = CreateSampleCbBtcUsdc();
        Assert.That(mid.RangePositionPercent, Is.EqualTo(50m));

        var inverted = new LiquidityPoolDetails(
            LiquidityPoolProtocol.UniswapV3,
            LiquidityPoolNetwork.Base,
            "1",
            priceLower: 1m / 90000m,
            priceUpper: 1m / 70000m,
            currentPrice: 1m / 80000m,
            invertPriceDisplay: true);
        Assert.That(inverted.RangePositionPercent, Is.EqualTo(50m).Within(0.01m));
    }

    [Test]
    public void Analytics_ComputesPnL_Hodl_ImpermanentLoss_AndFeeApr()
    {
        var details = CreateSampleCbBtcUsdc(
            initialDepositValue: 4800m,
            initialToken0Amount: 0.035m,
            initialToken1Amount: 2300m,
            openedDate: new DateOnly(2026, 1, 1),
            realizedFeesValue: 50m);

        // PositionValue = 5000, Uncollected = 100, Realized = 50 -> Total = 5150, PnL = +350 (+7.29%)
        Assert.That(details.CalculatePnL(), Is.EqualTo(350m));
        Assert.That(details.CalculatePnLPercentage(), Is.EqualTo(7.29m));

        // HODL = 0.035 * 80000 + 2300 = 2800 + 2300 = 5100 -> IL = 5000 - 5100 = -100 (-1.96%)
        Assert.That(details.CalculateHodlValue(), Is.EqualTo(5100m));
        Assert.That(details.CalculateImpermanentLoss(), Is.EqualTo(-100m));
        Assert.That(details.CalculateImpermanentLossPercentage(), Is.EqualTo(-1.96m));

        // Fee APR over 73 days: (150 / 4800) * (365 / 73) * 100 = 15.625 -> banker's rounding 15.62%
        var apr = details.CalculateEstimatedFeeApr(new DateOnly(2026, 3, 15));
        Assert.That(apr, Is.EqualTo(15.62m));
    }

    [Test]
    public void Analytics_ReturnsNullWhenOptionalInputsMissingOrSameDay()
    {
        var details = CreateSampleCbBtcUsdc(
            initialDepositValue: null,
            initialToken0Amount: null,
            initialToken1Amount: null,
            openedDate: null);

        Assert.That(details.CalculatePnL(), Is.Null);
        Assert.That(details.CalculatePnLPercentage(), Is.Null);
        Assert.That(details.CalculateHodlValue(), Is.Null);
        Assert.That(details.CalculateImpermanentLoss(), Is.Null);
        Assert.That(details.CalculateEstimatedFeeApr(), Is.Null);

        var sameDay = CreateSampleCbBtcUsdc(openedDate: new DateOnly(2026, 5, 1));
        Assert.That(sameDay.CalculateEstimatedFeeApr(new DateOnly(2026, 5, 1)), Is.Null);
    }

    [Test]
    public void BasicAssetDetails_RejectsLiquidityPoolAssetType()
    {
        Assert.Throws<ArgumentException>(() =>
            new BasicAssetDetails(AssetTypes.LiquidityPool, 1m, "LP", AssetPriceSource.Manual, 100m, "USD"));
    }

    [Test]
    public void Asset_UpdateLiquidityPoolState_EmitsEventAndSerializerRoundTrips()
    {
        var initial = CreateSampleCbBtcUsdc();
        var asset = Asset.Create(
            new AssetId("65f1a2b3c4d5e6f7a8b9c0d1"),
            new AssetName("cbBTC/USDC 0.05% (Base)"),
            initial,
            Icon.RestoreFromId(string.Empty),
            includeInNetWorth: true,
            visible: true,
            lastPriceUpdateAt: DateTime.UtcNow,
            createdAt: DateTime.UtcNow,
            displayOrder: 0,
            groupId: null,
            version: 0,
            isSold: false,
            dateSold: null,
            previousVisibility: true);
        asset.ClearEvents();

        var updated = initial.WithUpdatedPoolState(
            initial.Token0Symbol, initial.Token1Symbol, initial.Token0Address, initial.Token1Address,
            initial.Token0Decimals, initial.Token1Decimals, initial.FeeTierBps,
            initial.TickLower, initial.TickUpper, 113000,
            initial.PriceLower, initial.PriceUpper, 82000m,
            initial.InvertPriceDisplay, initial.LiquidityRaw,
            0.038m, 2000m, 0.0006m, 75m, 82000m, 1m);

        asset.UpdateLiquidityPoolState(updated);

        Assert.That(asset.Events.OfType<AssetPriceUpdatedEvent>().Count(), Is.EqualTo(1));
        Assert.That(asset.GetCurrentPrice(), Is.EqualTo(82000m));
        Assert.That(asset.GetCurrencyCode(), Is.EqualTo("USD"));

        var json = AssetDetailsSerializer.Serialize(asset.Details);
        var restored = (LiquidityPoolDetails)AssetDetailsSerializer.DeserializeDetails(AssetTypes.LiquidityPool, json);

        Assert.That(restored.Protocol, Is.EqualTo(LiquidityPoolProtocol.UniswapV3));
        Assert.That(restored.Network, Is.EqualTo(LiquidityPoolNetwork.Base));
        Assert.That(restored.PositionTokenId, Is.EqualTo("1234567"));
        Assert.That(restored.Token0Symbol, Is.EqualTo("cbBTC"));
        Assert.That(restored.Token1Symbol, Is.EqualTo("USDC"));
        Assert.That(restored.CurrentTick, Is.EqualTo(113000));
        Assert.That(restored.UncollectedFees1, Is.EqualTo(75m));
        Assert.That(restored.IncludeUncollectedFeesInValue, Is.True);
        Assert.That(restored.CustomRpcUrl, Is.EqualTo("https://mainnet.base.org"));
    }
}
