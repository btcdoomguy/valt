using Valt.App.Modules.Assets.Queries.GetAssetSummary;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Assets.Details;
using Valt.Tests.Builders;

namespace Valt.Tests.Application.Assets.Queries;

[TestFixture]
public class GetAssetSummaryHandlerTests : DatabaseTest
{
    private GetAssetSummaryHandler _handler = null!;

    private const decimal BtcEntryPrice = 50_000m;
    private const decimal BtcCurrentPrice = 60_000m;
    private const decimal BtcCollateral = 1m;
    private const decimal BtcContractCount = 1_000m;
    private const decimal BtcContractSizeUsd = 100m;

    private const decimal FiatEntryPrice = 50_000m;
    private const decimal FiatCurrentPrice = 55_000m;
    private const decimal FiatCollateral = 1_000m;
    private const decimal FiatLeverage = 10m;

    protected override async Task SeedDatabase()
    {
        var btcCollateralPosition = AssetBuilder.AnAsset()
            .WithName("BTC Collateral Long")
            .WithDetails(new LeveragedPositionDetails(
                collateral: BtcCollateral,
                entryPrice: BtcEntryPrice,
                leverage: 1m,
                liquidationPrice: 25_000m,
                currentPrice: BtcCurrentPrice,
                currencyCode: "USD",
                symbol: "BTC",
                priceSource: AssetPriceSource.Manual,
                isLong: true,
                inputMode: LeveragedPositionInputMode.Collateral,
                collateralAssetType: LeveragedPositionCollateralAssetType.Btc,
                contractCount: BtcContractCount,
                contractSizeUsd: BtcContractSizeUsd))
            .Build();

        var fiatCollateralPosition = AssetBuilder.AnAsset()
            .WithName("Fiat Collateral Long")
            .WithDetails(new LeveragedPositionDetails(
                collateral: FiatCollateral,
                entryPrice: FiatEntryPrice,
                leverage: FiatLeverage,
                liquidationPrice: 45_000m,
                currentPrice: FiatCurrentPrice,
                currencyCode: "USD",
                symbol: "BTC",
                priceSource: AssetPriceSource.Manual,
                isLong: true,
                inputMode: LeveragedPositionInputMode.Collateral,
                collateralAssetType: LeveragedPositionCollateralAssetType.Fiat))
            .Build();

        await _assetRepository.SaveAsync(btcCollateralPosition);
        await _assetRepository.SaveAsync(fiatCollateralPosition);
    }

    [SetUp]
    public void SetUpHandler()
    {
        _handler = new GetAssetSummaryHandler(_assetQueries);
    }

    [Test]
    public async Task HandleAsync_LongLeveragedPositions_UsePnlOnly()
    {
        var btcDetails = (LeveragedPositionDetails)AssetBuilder.AnAsset()
            .WithDetails(new LeveragedPositionDetails(
                BtcCollateral, BtcEntryPrice, 1m, 25_000m, BtcCurrentPrice, "USD",
                collateralAssetType: LeveragedPositionCollateralAssetType.Btc,
                contractCount: BtcContractCount, contractSizeUsd: BtcContractSizeUsd))
            .Build().Details;

        var fiatDetails = (LeveragedPositionDetails)AssetBuilder.AnAsset()
            .WithDetails(new LeveragedPositionDetails(
                FiatCollateral, FiatEntryPrice, FiatLeverage, 45_000m, FiatCurrentPrice, "USD"))
            .Build().Details;

        var expectedBtcPnl = btcDetails.CalculatePnL(BtcCurrentPrice);
        var expectedFiatPnl = fiatDetails.CalculatePnL(FiatCurrentPrice);
        var expectedTotalPnl = expectedBtcPnl + expectedFiatPnl;

        var expectedBtcCurrentValue = btcDetails.CalculateCurrentValue(BtcCurrentPrice);
        var expectedFiatCurrentValue = fiatDetails.CalculateCurrentValue(FiatCurrentPrice);
        var expectedTotalCurrentValue = expectedBtcCurrentValue + expectedFiatCurrentValue;

        var query = new GetAssetSummaryQuery
        {
            MainCurrencyCode = "USD",
            BtcPriceUsd = BtcCurrentPrice,
            FiatRates = new Dictionary<string, decimal> { ["USD"] = 1m }
        };

        var result = await _handler.HandleAsync(query);

        var expectedBtcSats = (long)((expectedBtcPnl / BtcCurrentPrice) * 100_000_000m);
        var expectedFiatSats = (long)((expectedFiatPnl / BtcCurrentPrice) * 100_000_000m);
        var expectedTotalSats = expectedBtcSats + expectedFiatSats;

        Assert.Multiple(() =>
        {
            Assert.That(result.TotalValueInMainCurrency, Is.EqualTo(expectedTotalPnl),
                "Total value should equal the combined PnL, not the combined current value");
            Assert.That(result.TotalValueInMainCurrency, Is.Not.EqualTo(expectedTotalCurrentValue),
                "Total value should not equal the combined current value (which includes BTC collateral)");
            Assert.That(result.TotalAssetsValueInMainCurrency, Is.EqualTo(expectedTotalPnl),
                "Total assets value should equal the combined PnL");
            Assert.That(result.TotalValueInSats, Is.EqualTo(expectedTotalSats),
                "Total sats should sum the per-asset PnL conversions at the BTC price");
        });
    }

    [Test]
    public async Task HandleAsync_LongBtcCollateralPosition_PnLIsLessThanCurrentValue()
    {
        var btcDetails = (LeveragedPositionDetails)AssetBuilder.AnAsset()
            .WithDetails(new LeveragedPositionDetails(
                BtcCollateral, BtcEntryPrice, 1m, 25_000m, BtcCurrentPrice, "USD",
                collateralAssetType: LeveragedPositionCollateralAssetType.Btc,
                contractCount: BtcContractCount, contractSizeUsd: BtcContractSizeUsd))
            .Build().Details;

        var expectedBtcPnl = btcDetails.CalculatePnL(BtcCurrentPrice);
        var expectedBtcCurrentValue = btcDetails.CalculateCurrentValue(BtcCurrentPrice);

        var query = new GetAssetSummaryQuery
        {
            MainCurrencyCode = "USD",
            BtcPriceUsd = BtcCurrentPrice,
            FiatRates = new Dictionary<string, decimal> { ["USD"] = 1m }
        };

        var result = await _handler.HandleAsync(query);

        Assert.That(expectedBtcPnl, Is.LessThan(expectedBtcCurrentValue),
            "Sanity check: the BTC-collateral position's PnL must be less than its current value (which includes collateral)");
        Assert.That(result.TotalValueInMainCurrency, Is.EqualTo(expectedBtcPnl + FiatPnl()),
            "The BTC-collateral position should contribute only its PnL to the total");
    }

    [Test]
    public async Task HandleAsync_LongFiatCollateralPosition_ContinuesToUsePnlOnly()
    {
        var fiatDetails = (LeveragedPositionDetails)AssetBuilder.AnAsset()
            .WithDetails(new LeveragedPositionDetails(
                FiatCollateral, FiatEntryPrice, FiatLeverage, 45_000m, FiatCurrentPrice, "USD"))
            .Build().Details;

        var expectedFiatPnl = fiatDetails.CalculatePnL(FiatCurrentPrice);

        var query = new GetAssetSummaryQuery
        {
            MainCurrencyCode = "USD",
            BtcPriceUsd = BtcCurrentPrice,
            FiatRates = new Dictionary<string, decimal> { ["USD"] = 1m }
        };

        var result = await _handler.HandleAsync(query);

        Assert.That(result.TotalValueInMainCurrency, Is.EqualTo(BtcPnl() + expectedFiatPnl),
            "The fiat-collateral position should continue to contribute only its PnL");
    }

    [Test]
    public async Task HandleAsync_ExcludesSoldAssets_FromTotals()
    {
        var soldAsset = AssetBuilder.AStockAsset("SOLD", 1000m, 10)
            .WithSold(true)
            .WithDateSold(new DateOnly(2025, 1, 15))
            .Build();
        await _assetRepository.SaveAsync(soldAsset);

        var expectedTotalValue = BtcPnl() + FiatPnl();

        var query = new GetAssetSummaryQuery
        {
            MainCurrencyCode = "USD",
            BtcPriceUsd = BtcCurrentPrice,
            FiatRates = new Dictionary<string, decimal> { ["USD"] = 1m }
        };

        var result = await _handler.HandleAsync(query);

        Assert.Multiple(() =>
        {
            Assert.That(result.TotalAssets, Is.EqualTo(2), "Sold asset should not be counted in TotalAssets");
            Assert.That(result.VisibleAssets, Is.EqualTo(2), "Sold asset should not be counted in VisibleAssets");
            Assert.That(result.TotalValueInMainCurrency, Is.EqualTo(expectedTotalValue), "Sold asset value should not be included in total");
        });
    }

    [Test]
    public async Task HandleAsync_CryptoAssets_IncludedInCryptoValueInSats_AndNonCryptoExcluded()
    {
        var cryptoAsset = AssetBuilder.ACryptoAsset("BTC", price: 30_000m, quantity: 1m).Build(); // $30,000 = 50M sats @ $60k
        var stockAsset = AssetBuilder.AStockAsset("AAPL", price: 1_500m, quantity: 10m).Build();   // $15,000 = 25M sats @ $60k
        await _assetRepository.SaveAsync(cryptoAsset);
        await _assetRepository.SaveAsync(stockAsset);

        try
        {
            var query = new GetAssetSummaryQuery
            {
                MainCurrencyCode = "USD",
                BtcPriceUsd = BtcCurrentPrice,
                FiatRates = new Dictionary<string, decimal> { ["USD"] = 1m }
            };

            var result = await _handler.HandleAsync(query);

            var expectedCryptoSats = (long)((30_000m / BtcCurrentPrice) * 100_000_000m);
            var expectedStockSats = (long)((15_000m / BtcCurrentPrice) * 100_000_000m);
            var expectedSeedSats = (long)((BtcPnl() / BtcCurrentPrice) * 100_000_000m) +
                                   (long)((FiatPnl() / BtcCurrentPrice) * 100_000_000m);

            Assert.Multiple(() =>
            {
                Assert.That(result.CryptoValueInSats, Is.EqualTo(expectedCryptoSats),
                    "CryptoValueInSats should include only AssetTypes.Crypto assets");
                Assert.That(result.TotalValueInSats, Is.EqualTo(expectedSeedSats + expectedCryptoSats + expectedStockSats),
                    "TotalValueInSats should include both crypto and non-crypto assets");
            });
        }
        finally
        {
            await _assetRepository.DeleteAsync(cryptoAsset);
            await _assetRepository.DeleteAsync(stockAsset);
        }
    }

    [Test]
    public async Task HandleAsync_SoldOrExcludedCryptoAssets_ExcludedFromCryptoValueInSats()
    {
        var activeCrypto = AssetBuilder.ACryptoAsset("BTC", price: 30_000m, quantity: 1m).Build();
        var excludedCrypto = AssetBuilder.ACryptoAsset("ETH", price: 3_000m, quantity: 2m)
            .WithIncludeInNetWorth(false)
            .Build();
        var soldCrypto = AssetBuilder.ACryptoAsset("SOL", price: 200m, quantity: 10m)
            .WithSold(true)
            .WithDateSold(new DateOnly(2025, 2, 1))
            .Build();

        await _assetRepository.SaveAsync(activeCrypto);
        await _assetRepository.SaveAsync(excludedCrypto);
        await _assetRepository.SaveAsync(soldCrypto);

        try
        {
            var query = new GetAssetSummaryQuery
            {
                MainCurrencyCode = "USD",
                BtcPriceUsd = BtcCurrentPrice,
                FiatRates = new Dictionary<string, decimal> { ["USD"] = 1m }
            };

            var result = await _handler.HandleAsync(query);

            var expectedCryptoSats = (long)((30_000m / BtcCurrentPrice) * 100_000_000m);
            Assert.That(result.CryptoValueInSats, Is.EqualTo(expectedCryptoSats),
                "Excluded and sold crypto assets must not contribute to CryptoValueInSats");
        }
        finally
        {
            await _assetRepository.DeleteAsync(activeCrypto);
            await _assetRepository.DeleteAsync(excludedCrypto);
            await _assetRepository.DeleteAsync(soldCrypto);
        }
    }

    [Test]
    public async Task HandleAsync_CustomBtcPriceUsd_RecalculatesBtcLeveragedPositionsOnly()
    {
        const decimal simulatedBtcPriceUsd = 100_000m;

        var ethPosition = AssetBuilder.AnAsset()
            .WithName("ETH Fiat Leverage")
            .WithDetails(new LeveragedPositionDetails(
                collateral: 2_000m,
                entryPrice: 3_000m,
                leverage: 5m,
                liquidationPrice: 2_500m,
                currentPrice: 3_300m,
                currencyCode: "USD",
                symbol: "ETH"))
            .Build();

        var legacyBtcPosition = AssetBuilder.AnAsset()
            .WithName("Legacy BTC Leverage (no symbol)")
            .WithDetails(new LeveragedPositionDetails(
                collateral: 1_000m,
                entryPrice: 50_000m,
                leverage: 2m,
                liquidationPrice: 25_000m,
                currentPrice: 60_000m,
                currencyCode: "USD",
                symbol: null))
            .Build();

        await _assetRepository.SaveAsync(ethPosition);
        await _assetRepository.SaveAsync(legacyBtcPosition);

        try
        {
            var btcDetails = (LeveragedPositionDetails)AssetBuilder.AnAsset()
                .WithDetails(new LeveragedPositionDetails(
                    BtcCollateral, BtcEntryPrice, 1m, 25_000m, BtcCurrentPrice, "USD",
                    symbol: "BTC",
                    collateralAssetType: LeveragedPositionCollateralAssetType.Btc,
                    contractCount: BtcContractCount, contractSizeUsd: BtcContractSizeUsd))
                .Build().Details;

            var fiatBtcDetails = (LeveragedPositionDetails)AssetBuilder.AnAsset()
                .WithDetails(new LeveragedPositionDetails(
                    FiatCollateral, FiatEntryPrice, FiatLeverage, 45_000m, FiatCurrentPrice, "USD",
                    symbol: "BTC"))
                .Build().Details;

            var ethDetails = (LeveragedPositionDetails)ethPosition.Details;
            var legacyBtcDetails = (LeveragedPositionDetails)legacyBtcPosition.Details;

            var expectedBtcPnl = btcDetails.CalculatePnL(simulatedBtcPriceUsd);
            var expectedFiatBtcPnl = fiatBtcDetails.CalculatePnL(simulatedBtcPriceUsd);
            var expectedLegacyBtcPnl = legacyBtcDetails.CalculatePnL(simulatedBtcPriceUsd);
            var expectedEthPnl = ethDetails.CalculatePnL(3_300m); // Unchanged by BTC simulation
            var expectedTotal = expectedBtcPnl + expectedFiatBtcPnl + expectedLegacyBtcPnl + expectedEthPnl;

            var result = await _handler.HandleAsync(new GetAssetSummaryQuery
            {
                MainCurrencyCode = "USD",
                BtcPriceUsd = BtcCurrentPrice,
                FiatRates = new Dictionary<string, decimal> { ["USD"] = 1m },
                CustomBtcPriceUsd = simulatedBtcPriceUsd
            });

            var expectedSats =
                (long)((expectedBtcPnl / simulatedBtcPriceUsd) * 100_000_000m) +
                (long)((expectedFiatBtcPnl / simulatedBtcPriceUsd) * 100_000_000m) +
                (long)((expectedLegacyBtcPnl / simulatedBtcPriceUsd) * 100_000_000m) +
                (long)((expectedEthPnl / simulatedBtcPriceUsd) * 100_000_000m);

            Assert.Multiple(() =>
            {
                Assert.That(result.TotalValueInMainCurrency, Is.EqualTo(expectedTotal));
                Assert.That(result.TotalAssetsValueInMainCurrency, Is.EqualTo(expectedTotal));
                Assert.That(result.TotalValueInSats, Is.EqualTo(expectedSats));
            });
        }
        finally
        {
            await _assetRepository.DeleteAsync(ethPosition);
            await _assetRepository.DeleteAsync(legacyBtcPosition);
        }
    }

    private decimal BtcPnl()
    {
        var details = (LeveragedPositionDetails)AssetBuilder.AnAsset()
            .WithDetails(new LeveragedPositionDetails(
                BtcCollateral, BtcEntryPrice, 1m, 25_000m, BtcCurrentPrice, "USD",
                collateralAssetType: LeveragedPositionCollateralAssetType.Btc,
                contractCount: BtcContractCount, contractSizeUsd: BtcContractSizeUsd))
            .Build().Details;
        return details.CalculatePnL(BtcCurrentPrice);
    }

    private decimal FiatPnl()
    {
        var details = (LeveragedPositionDetails)AssetBuilder.AnAsset()
            .WithDetails(new LeveragedPositionDetails(
                FiatCollateral, FiatEntryPrice, FiatLeverage, 45_000m, FiatCurrentPrice, "USD"))
            .Build().Details;
        return details.CalculatePnL(FiatCurrentPrice);
    }
}
