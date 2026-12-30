using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;
using Valt.App;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Common;
using Valt.Core.Modules.Assets;
using Valt.Infra.Crawlers.HistoricPriceCrawlers;
using Valt.Infra.Crawlers.LivePriceCrawlers.Bitcoin.Providers;
using Valt.Infra.Crawlers.LivePriceCrawlers.Fiat.Providers;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Tools;
using Valt.Infra.Modules.Assets.PriceProviders;
using Valt.Infra.Settings;
using Valt.Tests.Builders;

namespace Valt.Tests.Mcp;

[TestFixture]
public class AssetToolsTests : IntegrationTest
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private CurrencySettings _currencySettings = null!;
    private INotificationPublisher _mockPublisher = null!;
    private ILiquidityPoolStateFetcher _mockPoolFetcher = null!;
    private IBitcoinPriceProvider _mockBitcoinPriceProvider = null!;
    private IFiatPriceProviderSelector _mockFiatPriceProviderSelector = null!;
    private ILocalHistoricalPriceProvider _mockHistoricalPriceProvider = null!;

    [OneTimeSetUp]
    public void AddApplicationLayer()
    {
        _serviceCollection.AddValtApp();

        _mockPoolFetcher = Substitute.For<ILiquidityPoolStateFetcher>();
        _mockBitcoinPriceProvider = Substitute.For<IBitcoinPriceProvider>();
        _mockFiatPriceProviderSelector = Substitute.For<IFiatPriceProviderSelector>();
        _mockHistoricalPriceProvider = Substitute.For<ILocalHistoricalPriceProvider>();

        ReplaceService(_mockPoolFetcher);
        ReplaceService(_mockBitcoinPriceProvider);
        ReplaceService(_mockFiatPriceProviderSelector);
        ReplaceService(_mockHistoricalPriceProvider);
    }

    [SetUp]
    public new void SetUp()
    {
        _queryDispatcher = _serviceProvider.GetRequiredService<IQueryDispatcher>();
        _commandDispatcher = _serviceProvider.GetRequiredService<ICommandDispatcher>();
        _currencySettings = _serviceProvider.GetRequiredService<CurrencySettings>();
        _currencySettings.MainFiatCurrency = "USD";
        _mockPublisher = Substitute.For<INotificationPublisher>();

        _localDatabase.GetAssets().DeleteAll();
        _localDatabase.GetAccounts().DeleteAll();
        _mockPoolFetcher.ClearReceivedCalls();
    }

    private async Task<string> GetSingleAssetIdAsync()
    {
        var assets = await AssetTools.GetAssets(_queryDispatcher);
        return assets.Single().Id;
    }

    [Test]
    public async Task EditAsset_BasicAssetPartialUpdate_PreservesOmittedFieldsAndPublishesNotification()
    {
        var createResult = await AssetTools.CreateBasicAsset(
            _commandDispatcher,
            Substitute.For<INotificationPublisher>(),
            name: "Apple Stock",
            assetType: (int)AssetTypes.Stock,
            currencyCode: "USD",
            symbol: "AAPL",
            quantity: 10m,
            currentPrice: 180m,
            priceSource: (int)AssetPriceSource.YahooFinance);

        Assert.That(createResult, Does.StartWith("Basic asset created with ID: "));
        var assetId = await GetSingleAssetIdAsync();

        var response = await AssetTools.EditAsset(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            assetId: assetId,
            name: "Apple Inc.",
            currentPrice: 195m);

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var updated = await AssetTools.GetAsset(_queryDispatcher, assetId);
        Assert.That(updated, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Name, Is.EqualTo("Apple Inc."));
            Assert.That(updated.CurrentPrice, Is.EqualTo(195m));
            Assert.That(updated.Quantity, Is.EqualTo(10m));
            Assert.That(updated.Symbol, Is.EqualTo("AAPL"));
            Assert.That(updated.CurrencyCode, Is.EqualTo("USD"));
            Assert.That(updated.PriceSourceId, Is.EqualTo((int)AssetPriceSource.YahooFinance));
        });
    }

    [Test]
    public async Task EditAsset_BtcLoanPartialUpdate_PreservesOmittedFieldsAndPublishesNotification()
    {
        var priceProviderSelector = Substitute.For<IAssetPriceProviderSelector>();
        var createResult = await AssetTools.CreateBtcLoan(
            _commandDispatcher,
            Substitute.For<INotificationPublisher>(),
            priceProviderSelector,
            name: "HodlHodl Loan #1",
            currencyCode: "USD",
            platformName: "HodlHodl",
            collateralSats: 50_000_000L,
            loanAmount: 15_000m,
            apr: 0.12m,
            initialLtv: 50m,
            liquidationLtv: 80m,
            marginCallLtv: 70m,
            loanStartDate: "2026-01-15");

        Assert.That(createResult, Does.StartWith("BTC loan created with ID: "));
        var assetId = await GetSingleAssetIdAsync();

        var response = await AssetTools.EditAsset(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            assetId: assetId,
            platformName: "Ledn");

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var updated = await AssetTools.GetAsset(_queryDispatcher, assetId);
        Assert.That(updated, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.PlatformName, Is.EqualTo("Ledn"));
            Assert.That(updated.Name, Is.EqualTo("HodlHodl Loan #1"));
            Assert.That(updated.CollateralSats, Is.EqualTo(50_000_000L));
            Assert.That(updated.LoanAmount, Is.EqualTo(15_000m));
            Assert.That(updated.Apr, Is.EqualTo(0.12m));
        });
    }

    [Test]
    public async Task EditAsset_NonExistentAsset_ReturnsErrorAndDoesNotPublishNotification()
    {
        var response = await AssetTools.EditAsset(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            assetId: "64b000000000000000000001",
            name: "Updated Name");

        Assert.That(response, Does.StartWith("Error: Asset with ID"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task EditAsset_BasicAssetWithInvalidPriceSource_ReturnsErrorAndDoesNotPublishNotification()
    {
        var createResult = await AssetTools.CreateBasicAsset(
            _commandDispatcher,
            Substitute.For<INotificationPublisher>(),
            name: "Bitcoin",
            assetType: (int)AssetTypes.Crypto,
            currencyCode: "USD",
            symbol: "BTC",
            quantity: 1m,
            currentPrice: 80_000m,
            priceSource: (int)AssetPriceSource.Manual);

        var assetId = await GetSingleAssetIdAsync();

        var response = await AssetTools.EditAsset(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            assetId: assetId,
            priceSource: 2);

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task EditAsset_InvalidDateString_ReturnsErrorAndDoesNotPublishNotification()
    {
        var createResult = await AssetTools.CreateBasicAsset(
            _commandDispatcher,
            Substitute.For<INotificationPublisher>(),
            name: "Gold",
            assetType: (int)AssetTypes.Commodity,
            currencyCode: "USD",
            symbol: "XAU",
            quantity: 2m,
            currentPrice: 2_500m,
            priceSource: (int)AssetPriceSource.Manual);

        var assetId = await GetSingleAssetIdAsync();

        var response = await AssetTools.EditAsset(
            _commandDispatcher,
            _queryDispatcher,
            _mockPublisher,
            assetId: assetId,
            acquisitionDate: "15-01-2026");

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task GetBtcLoansDashboard_WhenLiveProvidersThrow_FallsBackToHistoricalPricesAndResolvesBtcStack()
    {
        var btcAccount = BtcAccountBuilder.AnAccount()
            .WithName("Cold Storage")
            .WithSats(200_000_000L)
            .Build();
        _localDatabase.GetAccounts().Insert(btcAccount);

        var priceProviderSelector = Substitute.For<IAssetPriceProviderSelector>();
        await AssetTools.CreateBtcLoan(
            _commandDispatcher,
            Substitute.For<INotificationPublisher>(),
            priceProviderSelector,
            name: "Unchained Loan",
            currencyCode: "USD",
            platformName: "Unchained",
            collateralSats: 100_000_000L,
            loanAmount: 25_000m,
            apr: 0.10m,
            initialLtv: 40m,
            liquidationLtv: 80m,
            marginCallLtv: 70m,
            loanStartDate: "2026-01-01");

        _mockBitcoinPriceProvider.GetAsync()
            .ThrowsAsync(new HttpRequestException("Offline"));
        _mockFiatPriceProviderSelector.GetAsync(Arg.Any<List<FiatCurrency>>())
            .ThrowsAsync(new HttpRequestException("Offline"));

        _mockHistoricalPriceProvider.GetUsdBitcoinRateAtAsync(Arg.Any<DateOnly>())
            .Returns(80_000m);
        _mockHistoricalPriceProvider.GetAllFiatRatesAtAsync(Arg.Any<DateOnly>())
            .Returns(new List<ILocalHistoricalPriceProvider.FiatRate>
            {
                new(FiatCurrency.Usd, 1m, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)))
            });

        var dashboard = await AssetTools.GetBtcLoansDashboard(
            _queryDispatcher,
            _currencySettings,
            _mockBitcoinPriceProvider,
            _mockFiatPriceProviderSelector,
            _mockHistoricalPriceProvider);

        Assert.That(dashboard, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(dashboard.HasActiveLoans, Is.True);
            Assert.That(dashboard.ActiveLoansCount, Is.EqualTo(1));
            Assert.That(dashboard.TotalCollateralSats, Is.EqualTo(100_000_000L));
            Assert.That(dashboard.TotalBtcStackSats, Is.EqualTo(200_000_000L));
            Assert.That(dashboard.TotalCollateralFiatInMainCurrency, Is.EqualTo(80_000m));
            Assert.That(dashboard.TotalBorrowedInMainCurrency, Is.EqualTo(25_000m));
        });
    }

    [Test]
    public async Task PreviewLiquidityPool_DelegatesToFetcherAndReturnsSnapshot()
    {
        var expected = new LiquidityPoolSnapshotDTO
        {
            Protocol = LiquidityPoolProtocol.UniswapV3,
            Network = LiquidityPoolNetwork.Base,
            PositionTokenId = "987654",
            Token0Symbol = "cbBTC",
            Token1Symbol = "USDC",
            Token0Address = "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf",
            Token1Address = "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913",
            Token0Decimals = 8,
            Token1Decimals = 6,
            FeeTierBps = 500,
            TickLower = 110000,
            TickUpper = 115000,
            CurrentTick = 112000,
            PriceLower = 70000m,
            PriceUpper = 90000m,
            CurrentPrice = 80000m,
            InvertPriceDisplay = false,
            LiquidityRaw = "500000000000",
            Token0Amount = 0.05m,
            Token1Amount = 2000m,
            UncollectedFees0 = 0.001m,
            UncollectedFees1 = 50m,
            Token0PriceUsd = 80000m,
            Token1PriceUsd = 1m,
            PositionValueUsd = 6000m,
            UncollectedFeesUsd = 130m,
            RangeStatus = LiquidityPoolRangeStatus.InRange,
            SuggestedName = "cbBTC/USDC 0.05% (Base)"
        };

        _mockPoolFetcher.FetchPositionStateAsync(
                LiquidityPoolNetwork.Base,
                LiquidityPoolProtocol.UniswapV3,
                "987654",
                "https://rpc.example.com",
                Arg.Any<CancellationToken>())
            .Returns(expected);

        var actual = await AssetTools.PreviewLiquidityPool(
            _queryDispatcher,
            protocol: (int)LiquidityPoolProtocol.UniswapV3,
            network: (int)LiquidityPoolNetwork.Base,
            positionTokenId: "987654",
            customRpcUrl: "https://rpc.example.com");

        Assert.That(actual, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(actual!.PositionTokenId, Is.EqualTo("987654"));
            Assert.That(actual.PositionValueUsd, Is.EqualTo(6000m));
            Assert.That(actual.SuggestedName, Is.EqualTo("cbBTC/USDC 0.05% (Base)"));
        });
    }

    [Test]
    public async Task PreviewLiquidityPool_InvalidEnumBounds_ReturnsNullWithoutCallingFetcher()
    {
        var actual = await AssetTools.PreviewLiquidityPool(
            _queryDispatcher,
            protocol: 999,
            network: (int)LiquidityPoolNetwork.Base,
            positionTokenId: "987654");

        Assert.That(actual, Is.Null);
        await _mockPoolFetcher.DidNotReceive().FetchPositionStateAsync(
            Arg.Any<LiquidityPoolNetwork>(),
            Arg.Any<LiquidityPoolProtocol>(),
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }
}
