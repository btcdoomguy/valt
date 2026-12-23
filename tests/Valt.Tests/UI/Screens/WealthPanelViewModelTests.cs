using System.Drawing;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Assets.Queries.GetAssetSummary;
using Valt.App.Modules.Budget.Accounts.DTOs;
using Valt.Core.Common;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel;
using Valt.Infra.Settings;
using Valt.UI.Lang;
using Valt.UI.State;
using Valt.UI.Views.Main.Tabs.Reports.Panels;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.Tests.UI.Screens;

[TestFixture]
public class WealthPanelViewModelTests
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ILocalDatabase _localDatabase = null!;
    private INotificationPublisher _notificationPublisher = null!;
    private CurrencySettings _currencySettings = null!;
    private RatesState _ratesState = null!;
    private CustomBtcPriceState _customBtcPriceState = null!;
    private AccountsTotalState _accountsTotalState = null!;
    private TestLogger<WealthPanelViewModel> _logger = null!;

    [SetUp]
    public void SetUp()
    {
        TransactionGridResources.InitializeForTesting();
        WeakReferenceMessenger.Default.Reset();

        _queryDispatcher = Substitute.For<IQueryDispatcher>();
        _localDatabase = Substitute.For<ILocalDatabase>();
        _notificationPublisher = Substitute.For<INotificationPublisher>();
        _currencySettings = new CurrencySettings(_localDatabase, _notificationPublisher)
        {
            MainFiatCurrency = FiatCurrency.Usd.Code
        };
        _ratesState = new RatesState
        {
            BitcoinPrice = 50_000m,
            FiatRates = new Dictionary<string, decimal> { [FiatCurrency.Usd.Code] = 1m }
        };
        _customBtcPriceState = new CustomBtcPriceState();
        _accountsTotalState = new AccountsTotalState(
            _currencySettings,
            _ratesState,
            _customBtcPriceState,
            _queryDispatcher,
            Substitute.For<ILogger<AccountsTotalState>>());
        _logger = new TestLogger<WealthPanelViewModel>();

        _accountsTotalState.AccountSummaries = new AccountSummariesDTO(
        [
            new AccountSummaryDTO(
                Id: "btc-wallet",
                Type: "btc",
                Name: "BTC Wallet",
                Visible: true,
                IconId: null,
                Unicode: '\0',
                Color: Color.Empty,
                Currency: null,
                CurrencyDisplayName: null,
                IsBtcAccount: true,
                FiatTotal: null,
                SatsTotal: 100_000_000L, // 1 BTC
                HasFutureTotal: false,
                FutureFiatTotal: null,
                FutureSatsTotal: null,
                GroupId: null,
                GroupName: null)
        ]);

        _accountsTotalState.AssetSummary = new AssetSummaryDTO
        {
            TotalAssets = 1,
            VisibleAssets = 1,
            AssetsIncludedInNetWorth = 1,
            ValuesByCurrency = [],
            TotalAssetsValueInMainCurrency = 1_000m,
            TotalLiabilitiesInMainCurrency = 0m,
            LiabilitiesCount = 0,
            TotalValueInMainCurrency = 1_000m,
            TotalValueInSats = 2_000_000L,
            CryptoValueInSats = 0L
        };
    }

    [TearDown]
    public void TearDown()
    {
        WeakReferenceMessenger.Default.Reset();
        _localDatabase.Dispose();
        _ratesState.Dispose();
        _accountsTotalState.Dispose();
    }

    private WealthPanelViewModel CreateViewModel()
    {
        return new WealthPanelViewModel(
            _queryDispatcher,
            _accountsTotalState,
            _customBtcPriceState,
            _ratesState,
            _currencySettings,
            _logger);
    }

    [Test]
    public async Task RefreshAsync_WhenCustomBtcPriceActive_UsesSimulatedAssetSummaryInAssetsAndNetWorth()
    {
        _customBtcPriceState.CustomBtcPriceUsd = 100_000m;

        var simulatedSummary = new AssetSummaryDTO
        {
            TotalAssets = 1,
            VisibleAssets = 1,
            AssetsIncludedInNetWorth = 1,
            ValuesByCurrency = [],
            TotalAssetsValueInMainCurrency = 50_000m,
            TotalLiabilitiesInMainCurrency = 0m,
            LiabilitiesCount = 0,
            TotalValueInMainCurrency = 50_000m,
            TotalValueInSats = 50_000_000L,
            CryptoValueInSats = 0L
        };

        _queryDispatcher.DispatchAsync(
                Arg.Is<GetAssetSummaryQuery>(q => q.CustomBtcPriceUsd == 100_000m),
                Arg.Any<CancellationToken>())
            .Returns(simulatedSummary);

        var vm = CreateViewModel();
        await vm.RefreshAsync();

        var totalRow = vm.Data.Rows.First(r => r.LeftText == language.Transactions_Total);
        var totalFiatRow = vm.Data.Rows.First(r => r.LeftText == language.Transactions_TotalInFiat);
        var myAssetsRow = vm.Data.Rows.First(r => r.LeftText == language.Reports_Wealth_MyAssets);

        var expectedTotalSats = CurrencyDisplay.FormatSatsAsBitcoin(150_000_000L) + " BTC";
        var expectedTotalFiat = CurrencyDisplay.FormatFiat(150_000m, FiatCurrency.Usd.Code);
        var expectedAssetsFiat = CurrencyDisplay.FormatFiat(50_000m, FiatCurrency.Usd.Code);

        Assert.Multiple(() =>
        {
            Assert.That(totalRow.RightText, Is.EqualTo(expectedTotalSats));
            Assert.That(totalFiatRow.RightText, Is.EqualTo(expectedTotalFiat));
            Assert.That(myAssetsRow.RightText, Is.EqualTo(expectedAssetsFiat));
        });
    }

    [Test]
    public async Task RefreshAsync_WhenCustomBtcPriceInactive_DoesNotQueryAssetSummaryAndUsesLiveWealth()
    {
        var vm = CreateViewModel();
        await vm.RefreshAsync();

        await _queryDispatcher.DidNotReceive().DispatchAsync(
            Arg.Any<GetAssetSummaryQuery>(),
            Arg.Any<CancellationToken>());

        var totalFiatRow = vm.Data.Rows.First(r => r.LeftText == language.Transactions_TotalInFiat);
        var myAssetsRow = vm.Data.Rows.First(r => r.LeftText == language.Reports_Wealth_MyAssets);

        Assert.Multiple(() =>
        {
            Assert.That(totalFiatRow.RightText, Is.EqualTo(CurrencyDisplay.FormatFiat(51_000m, FiatCurrency.Usd.Code)));
            Assert.That(myAssetsRow.RightText, Is.EqualTo(CurrencyDisplay.FormatFiat(1_000m, FiatCurrency.Usd.Code)));
        });
    }
}
