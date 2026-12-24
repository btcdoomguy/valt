using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.App.Modules.SpendingAnalytics.DTOs;
using Valt.App.Modules.SpendingAnalytics.Queries;
using Valt.Core.Common;
using Valt.Core.Kernel.Factories;
using Valt.Core.Modules.Budget.Categories;
using Valt.Core.Modules.Budget.Transactions;
using Valt.Core.Modules.Budget.Transactions.Details;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Transactions;
using Valt.Infra.Modules.DataSources.Bitcoin;
using Valt.Infra.Modules.DataSources.Fiat;
using Valt.Infra.Modules.Reports;
using Valt.Infra.Modules.Reports.MonthlyTotals;
using Valt.Infra.Modules.Reports.Statistics;
using Valt.Infra.Modules.SpendingAnalytics.Queries;
using Valt.Infra.Settings;
using Valt.Tests.Builders;

namespace Valt.Tests.Reports;

[TestFixture]
public class BurnRateQueriesTests : DatabaseTest
{
    private AccountEntity _brlAccount = null!;
    private CategoryId _categoryId = null!;

    protected override Task SeedDatabase()
    {
        _categoryId = IdGenerator.Generate();

        _brlAccount = new FiatAccountBuilder()
        {
            Name = "BRL Account",
            FiatCurrency = FiatCurrency.Brl,
            Value = FiatValue.New(10000m)
        }.Build();
        _localDatabase.GetAccounts().Insert(_brlAccount);

        PriceDataBuilder.SeedRange(_priceDatabase, new DateTime(2024, 1, 1), new DateTime(2025, 12, 31), 100000m,
            (FiatCurrency.Brl.Code, 5.5m));

        return base.SeedDatabase();
    }

    [TearDown]
    public void TearDown()
    {
        _localDatabase.GetTransactions().DeleteAll();
    }

    [Test]
    public async Task Should_Calculate_Projection_When_Day_Greater_Than_Five()
    {
        var clock = new FakeClock(new DateTime(2025, 3, 15));
        AddExpenseTransaction(new DateOnly(2025, 1, 15), 1000m);
        AddExpenseTransaction(new DateOnly(2025, 2, 15), 1000m);
        AddExpenseTransaction(new DateOnly(2025, 3, 10), 750m);

        var result = await ExecuteQuery(clock, 10000m);

        var avgDaily = 750m / 15m;
        var projected = avgDaily * DateTime.DaysInMonth(2025, 3);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasData, Is.True);
            Assert.That(result.DayOfMonth, Is.EqualTo(15));
            Assert.That(result.SpentSoFar, Is.EqualTo(750m));
            Assert.That(result.AvgDailySpend, Is.EqualTo(avgDaily));
            Assert.That(result.ProjectedMonthEnd, Is.EqualTo(projected));
            Assert.That(result.MedianMonthlyExpenses, Is.EqualTo(1000m));
            Assert.That(result.VsMedianPercent, Is.EqualTo(Math.Round((projected - 1000m) / 1000m * 100, 2)));
        }
    }

    [Test]
    public async Task Should_Not_Project_When_Day_Less_Than_Five()
    {
        var clock = new FakeClock(new DateTime(2025, 3, 3));
        AddExpenseTransaction(new DateOnly(2025, 1, 15), 1000m);
        AddExpenseTransaction(new DateOnly(2025, 2, 15), 1000m);
        AddExpenseTransaction(new DateOnly(2025, 3, 2), 300m);

        var result = await ExecuteQuery(clock, 10000m);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasData, Is.True);
            Assert.That(result.DayOfMonth, Is.EqualTo(3));
            Assert.That(result.SpentSoFar, Is.EqualTo(300m));
            Assert.That(result.AvgDailySpend, Is.EqualTo(100m));
            Assert.That(result.ProjectedMonthEnd, Is.Null);
            Assert.That(result.VsMedianPercent, Is.Null);
        }
    }

    [Test]
    public async Task Should_Reuse_StatisticsReport_Median()
    {
        var clock = new FakeClock(new DateTime(2025, 3, 15));
        AddExpenseTransaction(new DateOnly(2025, 1, 15), 1000m);
        AddExpenseTransaction(new DateOnly(2025, 2, 15), 2000m);
        AddExpenseTransaction(new DateOnly(2025, 3, 10), 750m);

        var result = await ExecuteQuery(clock, 10000m);

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var monthlyTotalsReport = new MonthlyTotalsReport(clock, new NullLogger<MonthlyTotalsReport>(), _localDatabase);
        var statisticsReport = new StatisticsReport(clock, monthlyTotalsReport);
        var stats = await statisticsReport.GetAsync(FiatCurrency.Brl, 10000m, provider);

        Assert.That(result.MedianMonthlyExpenses, Is.EqualTo(stats.MedianMonthlyExpenses.Value));
    }

    [Test]
    public async Task Should_Return_VsMedian_Null_When_Median_Is_Zero()
    {
        var clock = new FakeClock(new DateTime(2025, 3, 15));
        AddExpenseTransaction(new DateOnly(2025, 3, 10), 750m);

        var result = await ExecuteQuery(clock, 10000m);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasData, Is.True);
            Assert.That(result.MedianMonthlyExpenses, Is.EqualTo(0m));
            Assert.That(result.VsMedianPercent, Is.Null);
        }
    }

    [Test]
    public async Task Should_Return_HasData_False_When_No_MTD_Transactions()
    {
        var clock = new FakeClock(new DateTime(2025, 3, 15));
        AddExpenseTransaction(new DateOnly(2025, 2, 15), 1000m);

        var result = await ExecuteQuery(clock, 10000m);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasData, Is.False);
            Assert.That(result.SpentSoFar, Is.EqualTo(0m));
            Assert.That(result.AvgDailySpend, Is.EqualTo(0m));
        }
    }

    [Test]
    public async Task Should_Reduce_SpentSoFar_When_Category_Filter_Excludes_One_Category()
    {
        var categoryA = IdGenerator.Generate();
        var categoryB = IdGenerator.Generate();
        InsertCategory(categoryA);
        InsertCategory(categoryB);

        var clock = new FakeClock(new DateTime(2025, 3, 15));
        AddExpenseTransaction(new DateOnly(2025, 3, 10), 300m, categoryA);
        AddExpenseTransaction(new DateOnly(2025, 3, 12), 700m, categoryB);

        var withBoth = await ExecuteQuery(clock, 10000m, [categoryA.ToString(), categoryB.ToString()]);
        var withOnlyA = await ExecuteQuery(clock, 10000m, [categoryA.ToString()]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(withBoth.SpentSoFar, Is.EqualTo(1000m));
            Assert.That(withOnlyA.SpentSoFar, Is.EqualTo(300m));
        }
    }

    [Test]
    public async Task Should_Reduce_SpentSoFar_When_Account_Filter_Excludes_One_Account()
    {
        var secondBrlAccount = new FiatAccountBuilder()
        {
            Name = "BRL Account 2",
            FiatCurrency = FiatCurrency.Brl,
            Value = FiatValue.New(5000m)
        }.Build();
        _localDatabase.GetAccounts().Insert(secondBrlAccount);

        var clock = new FakeClock(new DateTime(2025, 3, 15));
        AddExpenseTransaction(new DateOnly(2025, 3, 10), 300m);
        AddExpenseTransaction(new DateOnly(2025, 3, 12), 400m, _categoryId, secondBrlAccount);

        var allAccounts = await ExecuteQuery(clock, 10000m, [], []);
        var onlyFirstAccount = await ExecuteQuery(clock, 10000m, [], [_brlAccount.Id.ToString()]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(allAccounts.SpentSoFar, Is.EqualTo(700m));
            Assert.That(onlyFirstAccount.SpentSoFar, Is.EqualTo(300m));
        }
    }

    [Test]
    public async Task Should_Use_LiveBtcPrice_For_Today_And_Compute_RunwayMonths()
    {
        var btcAccount = new BtcAccountBuilder()
        {
            Name = "BTC Account",
            Value = BtcValue.ParseBitcoin(1m)
        }.Build();
        _localDatabase.GetAccounts().Insert(btcAccount);

        var today = new DateOnly(2025, 3, 15);
        var clock = new FakeClock(today.ToDateTime(TimeOnly.MinValue));

        // 0.001 BTC = 100_000 sats expense today. At live BTC price $120_000 and BRL 5.5, 0.001 * 120_000 * 5.5 = 660 BRL
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Id = IdGenerator.Generate(),
            CategoryId = _categoryId,
            Date = today,
            Name = "BTC Expense Today",
            AutoSatAmountDetails = AutoSatAmountDetails.Pending,
            TransactionDetails = new BitcoinDetails(btcAccount.Id.ToString(), BtcValue.ParseSats(100_000), false)
        }.Build());

        var monthlyTotalsReport = new MonthlyTotalsReport(clock, new NullLogger<MonthlyTotalsReport>(), _localDatabase);
        var statisticsReport = new StatisticsReport(clock, monthlyTotalsReport);
        var currencySettings = new CurrencySettings(_localDatabase, Substitute.For<INotificationPublisher>())
        {
            MainFiatCurrency = FiatCurrency.Brl.Code
        };
        var factory = new ReportDataProviderFactory(_priceDatabase, _localDatabase, clock);
        var sut = new BurnRateQueries(factory, monthlyTotalsReport, statisticsReport, clock, currencySettings);

        var result = await sut.GetBurnRateAsync(new GetBurnRateQuery
        {
            CurrentWealthInFiat = 13_640m,
            LiveBtcPriceUsd = 120_000m
        });

        var expectedTodaySpend = 660m;
        var expectedMonthlyBurn = (expectedTodaySpend / 15m) * DateTime.DaysInMonth(2025, 3);
        var expectedRunway = Math.Round(13_640m / expectedMonthlyBurn, 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasData, Is.True);
            Assert.That(result.SpentSoFar, Is.EqualTo(expectedTodaySpend));
            Assert.That(result.RunwayMonths, Is.EqualTo(expectedRunway));
        }
    }

    [Test]
    public async Task Should_Reuse_Cached_Baseline_On_Subsequent_Live_Ticks()
    {
        var today = new DateOnly(2025, 3, 15);
        var clock = new FakeClock(today.ToDateTime(TimeOnly.MinValue));
        AddExpenseTransaction(new DateOnly(2025, 2, 15), 1000m);
        AddExpenseTransaction(new DateOnly(2025, 3, 10), 500m);

        var provider = await new ReportDataProviderFactory(_priceDatabase, _localDatabase, clock).CreateAsync();
        var factory = Substitute.For<IReportDataProviderFactory>();
        factory.CreateAsync(Arg.Any<bool>()).Returns(provider);

        var realMonthlyTotals = new MonthlyTotalsReport(clock, new NullLogger<MonthlyTotalsReport>(), _localDatabase);
        var monthlyTotalsSpy = Substitute.For<IMonthlyTotalsReport>();
        monthlyTotalsSpy.GetAsync(
                Arg.Any<DateOnly>(),
                Arg.Any<DateOnlyRange>(),
                Arg.Any<FiatCurrency>(),
                Arg.Any<IReportDataProvider>(),
                Arg.Any<IReadOnlySet<string>?>())
            .Returns(ci => realMonthlyTotals.GetAsync(
                ci.ArgAt<DateOnly>(0),
                ci.ArgAt<DateOnlyRange>(1),
                ci.ArgAt<FiatCurrency>(2),
                ci.ArgAt<IReportDataProvider>(3),
                ci.ArgAt<IReadOnlySet<string>?>(4)));

        var realStats = new StatisticsReport(clock, realMonthlyTotals);
        var statsSpy = Substitute.For<IStatisticsReport>();
        statsSpy.GetAsync(
                Arg.Any<FiatCurrency>(),
                Arg.Any<decimal>(),
                Arg.Any<IReportDataProvider>(),
                Arg.Any<IReadOnlySet<string>?>())
            .Returns(ci => realStats.GetAsync(
                ci.ArgAt<FiatCurrency>(0),
                ci.ArgAt<decimal>(1),
                ci.ArgAt<IReportDataProvider>(2),
                ci.ArgAt<IReadOnlySet<string>?>(3)));

        var currencySettings = new CurrencySettings(_localDatabase, Substitute.For<INotificationPublisher>())
        {
            MainFiatCurrency = FiatCurrency.Brl.Code
        };

        var sut = new BurnRateQueries(factory, monthlyTotalsSpy, statsSpy, clock, currencySettings);

        var first = await sut.GetBurnRateAsync(new GetBurnRateQuery
        {
            CurrentWealthInFiat = 10_000m,
            LiveBtcPriceUsd = 100_000m
        });
        var second = await sut.GetBurnRateAsync(new GetBurnRateQuery
        {
            CurrentWealthInFiat = 12_000m,
            LiveBtcPriceUsd = 110_000m
        });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.SpentSoFar, Is.EqualTo(500m));
            Assert.That(second.SpentSoFar, Is.EqualTo(500m));
            Assert.That(second.RunwayMonths, Is.GreaterThan(first.RunwayMonths!.Value));
        }

        await statsSpy.Received(1).GetAsync(
            Arg.Any<FiatCurrency>(),
            Arg.Any<decimal>(),
            Arg.Any<IReportDataProvider>(),
            Arg.Any<IReadOnlySet<string>?>());
        await monthlyTotalsSpy.Received(1).GetAsync(
            Arg.Any<DateOnly>(),
            Arg.Any<DateOnlyRange>(),
            Arg.Any<FiatCurrency>(),
            Arg.Any<IReportDataProvider>(),
            Arg.Any<IReadOnlySet<string>?>());
    }

    [Test]
    public async Task Should_Invalidate_Cached_Baseline_When_Filter_Currency_Date_Or_Provider_Changes()
    {
        var currentToday = new DateOnly(2025, 3, 15);
        var clock = Substitute.For<Valt.Core.Kernel.Abstractions.Time.IClock>();
        clock.GetCurrentLocalDate().Returns(_ => currentToday);
        clock.GetCurrentDateTimeUtc().Returns(_ => currentToday.ToDateTime(TimeOnly.MinValue));

        AddExpenseTransaction(new DateOnly(2025, 2, 15), 1000m);
        AddExpenseTransaction(new DateOnly(2025, 3, 10), 500m);

        var realFactory = new ReportDataProviderFactory(_priceDatabase, _localDatabase, clock);
        var provider1 = await realFactory.CreateAsync();
        var provider2 = await realFactory.CreateAsync(forceRefresh: true);

        var currentProvider = provider1;
        var factory = Substitute.For<IReportDataProviderFactory>();
        factory.CreateAsync(Arg.Any<bool>()).Returns(_ => currentProvider);

        var realMonthlyTotals = new MonthlyTotalsReport(clock, new NullLogger<MonthlyTotalsReport>(), _localDatabase);
        var realStats = new StatisticsReport(clock, realMonthlyTotals);
        var statsSpy = Substitute.For<IStatisticsReport>();
        statsSpy.GetAsync(
                Arg.Any<FiatCurrency>(),
                Arg.Any<decimal>(),
                Arg.Any<IReportDataProvider>(),
                Arg.Any<IReadOnlySet<string>?>())
            .Returns(ci => realStats.GetAsync(
                ci.ArgAt<FiatCurrency>(0),
                ci.ArgAt<decimal>(1),
                ci.ArgAt<IReportDataProvider>(2),
                ci.ArgAt<IReadOnlySet<string>?>(3)));

        var currencySettings = new CurrencySettings(_localDatabase, Substitute.For<INotificationPublisher>())
        {
            MainFiatCurrency = FiatCurrency.Brl.Code
        };

        var sut = new BurnRateQueries(factory, realMonthlyTotals, statsSpy, clock, currencySettings);

        // 1. Initial call
        await sut.GetBurnRateAsync(new GetBurnRateQuery { CurrentWealthInFiat = 10_000m });
        // 2. AccountIds changed
        await sut.GetBurnRateAsync(new GetBurnRateQuery { CurrentWealthInFiat = 10_000m, AccountIds = [_brlAccount.Id.ToString()] });
        // 3. CategoryIds changed
        await sut.GetBurnRateAsync(new GetBurnRateQuery { CurrentWealthInFiat = 10_000m, CategoryIds = [_categoryId.ToString()!] });
        // 4. MainFiatCurrency changed
        currencySettings.MainFiatCurrency = FiatCurrency.Usd.Code;
        await sut.GetBurnRateAsync(new GetBurnRateQuery { CurrentWealthInFiat = 10_000m });
        // 5. Date changed
        currentToday = new DateOnly(2025, 3, 16);
        await sut.GetBurnRateAsync(new GetBurnRateQuery { CurrentWealthInFiat = 10_000m });
        // 6. Provider instance changed
        currentProvider = provider2;
        await sut.GetBurnRateAsync(new GetBurnRateQuery { CurrentWealthInFiat = 10_000m });

        await statsSpy.Received(6).GetAsync(
            Arg.Any<FiatCurrency>(),
            Arg.Any<decimal>(),
            Arg.Any<IReportDataProvider>(),
            Arg.Any<IReadOnlySet<string>?>());
    }

    [Test]
    public async Task Should_Combine_PriorDays_Mtd_And_Today_Live_Btc_And_Fiat_Expenses()
    {
        var btcAccount = new BtcAccountBuilder()
        {
            Name = "BTC Account",
            Value = BtcValue.ParseBitcoin(1m)
        }.Build();
        _localDatabase.GetAccounts().Insert(btcAccount);

        var today = new DateOnly(2025, 3, 15);
        var clock = new FakeClock(today.ToDateTime(TimeOnly.MinValue));

        // Prior days MTD: 400 BRL
        AddExpenseTransaction(new DateOnly(2025, 3, 10), 400m);
        // Today fiat expense: 150 BRL
        AddExpenseTransaction(today, 150m);
        // Today BTC expense: 100_000 sats = 0.001 BTC. At $120_000 * 6.0 BRL/USD = 720 BRL
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Id = IdGenerator.Generate(),
            CategoryId = _categoryId,
            Date = today,
            Name = "BTC Expense Today",
            AutoSatAmountDetails = AutoSatAmountDetails.Pending,
            TransactionDetails = new BitcoinDetails(btcAccount.Id.ToString(), BtcValue.ParseSats(100_000), false)
        }.Build());

        var monthlyTotalsReport = new MonthlyTotalsReport(clock, new NullLogger<MonthlyTotalsReport>(), _localDatabase);
        var statisticsReport = new StatisticsReport(clock, monthlyTotalsReport);
        var currencySettings = new CurrencySettings(_localDatabase, Substitute.For<INotificationPublisher>())
        {
            MainFiatCurrency = FiatCurrency.Brl.Code
        };
        var factory = new ReportDataProviderFactory(_priceDatabase, _localDatabase, clock);
        var sut = new BurnRateQueries(factory, monthlyTotalsReport, statisticsReport, clock, currencySettings);

        var result = await sut.GetBurnRateAsync(new GetBurnRateQuery
        {
            CurrentWealthInFiat = 20_000m,
            LiveBtcPriceUsd = 120_000m,
            LiveFiatRates = new Dictionary<string, decimal> { [FiatCurrency.Brl.Code] = 6.0m }
        });

        // Prior (400) + Today Fiat (150) + Today BTC (720) = 1270
        Assert.That(result.SpentSoFar, Is.EqualTo(1270m));
    }

    private async Task<BurnRateDataDto> ExecuteQuery(FakeClock clock, decimal currentWealth, string[] categoryIds)
    {
        return await ExecuteQuery(clock, currentWealth, categoryIds, [_brlAccount.Id.ToString()]);
    }

    private async Task<BurnRateDataDto> ExecuteQuery(FakeClock clock, decimal currentWealth, string[] categoryIds, string[] accountIds)
    {
        var monthlyTotalsReport = new MonthlyTotalsReport(clock, new NullLogger<MonthlyTotalsReport>(), _localDatabase);
        var statisticsReport = new StatisticsReport(clock, monthlyTotalsReport);
        var currencySettings = new CurrencySettings(_localDatabase, Substitute.For<INotificationPublisher>())
        {
            MainFiatCurrency = FiatCurrency.Brl.Code
        };
        var factory = new ReportDataProviderFactory(_priceDatabase, _localDatabase, clock);
        var sut = new BurnRateQueries(factory, monthlyTotalsReport, statisticsReport, clock, currencySettings);

        return await sut.GetBurnRateAsync(new GetBurnRateQuery
        {
            CurrentWealthInFiat = currentWealth,
            AccountIds = accountIds,
            CategoryIds = categoryIds
        });
    }

    private async Task<BurnRateDataDto> ExecuteQuery(FakeClock clock, decimal currentWealth)
    {
        return await ExecuteQuery(clock, currentWealth, []);
    }

    private void InsertCategory(CategoryId id)
    {
        _localDatabase.GetCategories().Insert(CategoryBuilder.ACategory()
            .WithId(id)
            .WithName($"Category {id}")
            .Build());
    }

    private void AddExpenseTransaction(DateOnly date, decimal amount, CategoryId categoryId, AccountEntity account)
    {
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Id = IdGenerator.Generate(),
            CategoryId = categoryId,
            Date = date,
            Name = $"Expense {date}",
            AutoSatAmountDetails = AutoSatAmountDetails.Pending,
            TransactionDetails = new FiatDetails(account.Id.ToString(), amount, false)
        }.Build());
    }

    private void AddExpenseTransaction(DateOnly date, decimal amount, CategoryId categoryId)
    {
        AddExpenseTransaction(date, amount, categoryId, _brlAccount);
    }

    private void AddExpenseTransaction(DateOnly date, decimal amount)
    {
        AddExpenseTransaction(date, amount, _categoryId);
    }
}
