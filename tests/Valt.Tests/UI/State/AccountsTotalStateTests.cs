using System.Drawing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Budget.Accounts.DTOs;
using Valt.Infra.DataAccess;
using Valt.Infra.Settings;
using Valt.UI.State;

namespace Valt.Tests.UI.State;

[TestFixture]
public class AccountsTotalStateTests
{
    private const decimal BtcPriceUsd = 50_000m;

    private RatesState _ratesState = null!;
    private CustomBtcPriceState _customBtcPriceState = null!;
    private CurrencySettings _currencySettings = null!;
    private AccountsTotalState _state = null!;

    [SetUp]
    public void SetUp()
    {
        var localDatabase = Substitute.For<ILocalDatabase>();
        var notificationPublisher = Substitute.For<INotificationPublisher>();

        _currencySettings = new CurrencySettings(localDatabase, notificationPublisher)
        {
            MainFiatCurrency = "USD"
        };

        _ratesState = new RatesState
        {
            BitcoinPrice = BtcPriceUsd,
            FiatRates = new Dictionary<string, decimal> { ["USD"] = 1m }
        };

        _customBtcPriceState = new CustomBtcPriceState();
        var queryDispatcher = Substitute.For<IQueryDispatcher>();

        _state = new AccountsTotalState(
            _currencySettings,
            _ratesState,
            _customBtcPriceState,
            queryDispatcher,
            NullLogger<AccountsTotalState>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        _state.Dispose();
        _ratesState.Dispose();
    }

    [Test]
    public void CurrentWealth_BtcAccountsAndNonCryptoAssets_ReducesBtcRatio()
    {
        _state.AccountSummaries = new AccountSummariesDTO([
            CreateBtcAccount("Cold Wallet", 100_000_000L) // 1 BTC = 100M sats
        ]);

        _state.AssetSummary = CreateAssetSummary(
            totalValueInMainCurrency: 50_000m,
            totalValueInSats: 100_000_000L, // $50k stock @ $50k BTC = 100M sats
            cryptoValueInSats: 0L);

        var wealth = _state.CurrentWealth;

        Assert.Multiple(() =>
        {
            Assert.That(wealth.WealthInSats, Is.EqualTo(100_000_000L));
            Assert.That(wealth.AssetsWealthInSats, Is.EqualTo(100_000_000L));
            Assert.That(wealth.NetWorthInSats, Is.EqualTo(200_000_000L));
            Assert.That(wealth.CryptoAssetsInSats, Is.EqualTo(0L));
            Assert.That(wealth.WealthInBtcRatio, Is.EqualTo(50.00m));
        });
    }

    [Test]
    public void CurrentWealth_FiatAccountsAndCryptoAssets_CountsCryptoAssetsInNumerator()
    {
        _state.AccountSummaries = new AccountSummariesDTO([
            CreateFiatAccount("Checking", 50_000m) // $50k = 100M sats @ $50k BTC
        ]);

        _state.AssetSummary = CreateAssetSummary(
            totalValueInMainCurrency: 50_000m,
            totalValueInSats: 100_000_000L,
            cryptoValueInSats: 100_000_000L);

        var wealth = _state.CurrentWealth;

        Assert.Multiple(() =>
        {
            Assert.That(wealth.WealthInSats, Is.EqualTo(0L));
            Assert.That(wealth.CryptoAssetsInSats, Is.EqualTo(100_000_000L));
            Assert.That(wealth.NetWorthInSats, Is.EqualTo(200_000_000L));
            Assert.That(wealth.WealthInBtcRatio, Is.EqualTo(50.00m));
        });
    }

    [Test]
    public void CurrentWealth_CombinedAccountsAndMixedAssets_ComputesExactRatio()
    {
        // BTC account: 100M sats ($50k)
        // Fiat account: $25k (50M sats)
        // Crypto asset: 50M sats ($25k)
        // Stock asset: 100M sats ($50k)
        // Numerator: 100M + 50M = 150M sats; Denominator: 150M + 150M = 300M sats -> 50.00%
        // Let's use non-50% numbers to verify exact formula:
        // BTC account: 60M sats, Crypto asset: 40M sats -> 100M numerator
        // Fiat account: $50k (100M sats), Stock asset: 100M sats -> 300M denominator -> 33.33%
        _state.AccountSummaries = new AccountSummariesDTO([
            CreateBtcAccount("Cold Wallet", 60_000_000L),
            CreateFiatAccount("Checking", 50_000m)
        ]);

        _state.AssetSummary = CreateAssetSummary(
            totalValueInMainCurrency: 70_000m,
            totalValueInSats: 140_000_000L,   // 40M crypto + 100M stock
            cryptoValueInSats: 40_000_000L);

        var wealth = _state.CurrentWealth;
        var expectedRatio = Math.Round((60_000_000L + 40_000_000L) / (decimal)wealth.NetWorthInSats * 100m, 2);

        Assert.Multiple(() =>
        {
            Assert.That(wealth.NetWorthInSats, Is.EqualTo(300_000_000L));
            Assert.That(wealth.CryptoAssetsInSats, Is.EqualTo(40_000_000L));
            Assert.That(wealth.WealthInBtcRatio, Is.EqualTo(expectedRatio));
            Assert.That(wealth.WealthInBtcRatio, Is.EqualTo(33.33m));
        });
    }

    [Test]
    public void CurrentWealth_NullAssetSummary_UsesAccountsOnlyRatio()
    {
        _state.AccountSummaries = new AccountSummariesDTO([
            CreateBtcAccount("Cold Wallet", 100_000_000L),
            CreateFiatAccount("Checking", 50_000m)
        ]);
        _state.AssetSummary = null;

        var wealth = _state.CurrentWealth;

        Assert.Multiple(() =>
        {
            Assert.That(wealth.CryptoAssetsInSats, Is.EqualTo(0L));
            Assert.That(wealth.AssetsWealthInSats, Is.EqualTo(0L));
            Assert.That(wealth.NetWorthInSats, Is.EqualTo(200_000_000L));
            Assert.That(wealth.WealthInBtcRatio, Is.EqualTo(50.00m));
        });
    }

    [Test]
    public void CurrentWealth_ZeroOrNegativeNetWorth_ReturnsZeroRatio()
    {
        _state.AccountSummaries = new AccountSummariesDTO([
            CreateBtcAccount("Cold Wallet", 50_000_000L)
        ]);

        // Liabilities exceed accounts
        _state.AssetSummary = CreateAssetSummary(
            totalValueInMainCurrency: -50_000m,
            totalValueInSats: -100_000_000L,
            cryptoValueInSats: 0L);

        var wealth = _state.CurrentWealth;

        Assert.Multiple(() =>
        {
            Assert.That(wealth.NetWorthInSats, Is.EqualTo(-50_000_000L));
            Assert.That(wealth.WealthInBtcRatio, Is.EqualTo(0m));
        });
    }

    private static AccountSummaryDTO CreateBtcAccount(string name, long satsTotal) =>
        new(
            Id: Guid.NewGuid().ToString(),
            Type: "Bitcoin",
            Name: name,
            Visible: true,
            IconId: null,
            Unicode: '\0',
            Color: Color.Orange,
            Currency: "BTC",
            CurrencyDisplayName: "Bitcoin",
            IsBtcAccount: true,
            FiatTotal: null,
            SatsTotal: satsTotal,
            HasFutureTotal: false,
            FutureFiatTotal: null,
            FutureSatsTotal: null,
            GroupId: null,
            GroupName: null);

    private static AccountSummaryDTO CreateFiatAccount(string name, decimal fiatTotal) =>
        new(
            Id: Guid.NewGuid().ToString(),
            Type: "Fiat",
            Name: name,
            Visible: true,
            IconId: null,
            Unicode: '\0',
            Color: Color.Green,
            Currency: "USD",
            CurrencyDisplayName: "USD",
            IsBtcAccount: false,
            FiatTotal: fiatTotal,
            SatsTotal: null,
            HasFutureTotal: false,
            FutureFiatTotal: null,
            FutureSatsTotal: null,
            GroupId: null,
            GroupName: null);

    private static AssetSummaryDTO CreateAssetSummary(
        decimal totalValueInMainCurrency,
        long totalValueInSats,
        long cryptoValueInSats) =>
        new()
        {
            TotalAssets = 1,
            VisibleAssets = 1,
            AssetsIncludedInNetWorth = 1,
            ValuesByCurrency = [],
            TotalAssetsValueInMainCurrency = totalValueInMainCurrency > 0 ? totalValueInMainCurrency : 0m,
            TotalLiabilitiesInMainCurrency = totalValueInMainCurrency < 0 ? -totalValueInMainCurrency : 0m,
            LiabilitiesCount = totalValueInMainCurrency < 0 ? 1 : 0,
            TotalValueInMainCurrency = totalValueInMainCurrency,
            TotalValueInSats = totalValueInSats,
            CryptoValueInSats = cryptoValueInSats
        };
}
