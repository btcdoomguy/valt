using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.SpendingAnalytics.DTOs;
using Valt.App.Modules.SpendingAnalytics.Queries;
using Valt.Infra.DataAccess;
using Valt.Infra.Settings;
using Valt.UI.Lang;
using Valt.UI.State;
using Valt.UI.Views.Main.Tabs.Reports.Panels;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.Tests.UI.Panels;

[TestFixture]
public class BurnRatePanelViewModelTests
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ILocalDatabase _localDatabase = null!;
    private INotificationPublisher _notificationPublisher = null!;
    private CurrencySettings _currencySettings = null!;
    private RatesState _ratesState = null!;
    private CustomBtcPriceState _customBtcPriceState = null!;
    private AccountsTotalState _accountsTotalState = null!;
    private ILogger<BurnRatePanelViewModel> _logger = null!;

    [SetUp]
    public void SetUp()
    {
        TransactionGridResources.InitializeForTesting();
        _queryDispatcher = Substitute.For<IQueryDispatcher>();
        _localDatabase = Substitute.For<ILocalDatabase>();
        _notificationPublisher = Substitute.For<INotificationPublisher>();
        _currencySettings = new CurrencySettings(_localDatabase, _notificationPublisher);
        _ratesState = new RatesState();
        _customBtcPriceState = new CustomBtcPriceState();
        var accountsTotalLogger = Substitute.For<ILogger<AccountsTotalState>>();
        _accountsTotalState = new AccountsTotalState(
            _currencySettings, _ratesState, _customBtcPriceState, _queryDispatcher, accountsTotalLogger);
        _logger = Substitute.For<ILogger<BurnRatePanelViewModel>>();
    }

    [TearDown]
    public void TearDown()
    {
        _accountsTotalState.Dispose();
        _ratesState.Dispose();
        _localDatabase.Dispose();
    }

    [Test]
    public async Task RefreshAsync_Forwards_LiveRates_And_Renders_Runway_Row()
    {
        // Arrange
        var fiatRates = new Dictionary<string, decimal> { ["BRL"] = 5.5m, ["EUR"] = 0.92m };
        _ratesState.BitcoinPrice = 95_000m;
        _ratesState.FiatRates = fiatRates;

        GetBurnRateQuery? capturedQuery = null;
        _queryDispatcher.DispatchAsync(Arg.Do<GetBurnRateQuery>(q => capturedQuery = q), Arg.Any<CancellationToken>())
            .Returns(new BurnRateDataDto
            {
                HasData = true,
                SpentSoFar = 2_000m,
                AvgDailySpend = 200m,
                ProjectedMonthEnd = 6_000m,
                MedianMonthlyExpenses = 5_000m,
                VsMedianPercent = 20m,
                DayOfMonth = 10,
                PrimaryCurrency = "USD",
                RunwayMonths = 14.5m
            });

        var sut = new BurnRatePanelViewModel(
            _queryDispatcher,
            _accountsTotalState,
            _ratesState,
            _currencySettings,
            _logger);

        // Act
        await sut.RefreshAsync();

        // Assert
        Assert.That(capturedQuery, Is.Not.Null);
        Assert.That(capturedQuery!.LiveBtcPriceUsd, Is.EqualTo(95_000m));
        Assert.That(capturedQuery.LiveFiatRates, Is.SameAs(fiatRates));

        var runwayRow = sut.Data.Rows.FirstOrDefault(r => r.LeftText == language.Reports_BurnRate_Runway);
        Assert.That(runwayRow, Is.Not.Null);
        var expectedRightText = string.Format(
            CultureInfo.CurrentCulture,
            language.Reports_BurnRate_Runway_MonthsFormat,
            14.5m);
        Assert.That(runwayRow!.RightText, Is.EqualTo(expectedRightText));
    }

    [Test]
    public async Task RefreshAsync_Omits_Runway_Row_When_RunwayMonths_Is_Null()
    {
        // Arrange
        _ratesState.BitcoinPrice = 80_000m;
        _queryDispatcher.DispatchAsync(Arg.Any<GetBurnRateQuery>(), Arg.Any<CancellationToken>())
            .Returns(new BurnRateDataDto
            {
                HasData = true,
                SpentSoFar = 1_000m,
                AvgDailySpend = 100m,
                ProjectedMonthEnd = 3_000m,
                MedianMonthlyExpenses = 4_000m,
                VsMedianPercent = -25m,
                DayOfMonth = 10,
                PrimaryCurrency = "USD",
                RunwayMonths = null
            });

        var sut = new BurnRatePanelViewModel(
            _queryDispatcher,
            _accountsTotalState,
            _ratesState,
            _currencySettings,
            _logger);

        // Act
        await sut.RefreshAsync();

        // Assert
        var runwayRow = sut.Data.Rows.FirstOrDefault(r => r.LeftText == language.Reports_BurnRate_Runway);
        Assert.That(runwayRow, Is.Null);
    }
}
