using NSubstitute;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Common;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Core.Modules.Budget.Accounts;
using Valt.Core.Modules.Budget.Categories;
using Valt.Core.Modules.Budget.Transactions.Details;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.DataSources.Bitcoin;
using Valt.Infra.Modules.DataSources.Fiat;
using Valt.Infra.Modules.Reports;
using Valt.Infra.Modules.Reports.AllTimeHigh;
using Valt.Tests.Builders;

namespace Valt.Tests.Reports;

[TestFixture]
public class AllTimeHighReportTests : DatabaseTest
{
    private AccountEntity _btcAccount = null!;
    private AccountEntity _usdAccount = null!;
    private AccountEntity _brlAccount = null!;
    private AccountEntity _eurAccount = null!;

    private static IAssetQueries CreateEmptyAssetQueries()
    {
        var queries = Substitute.For<IAssetQueries>();
        queries.GetNetWorthActiveAsync().Returns(Task.FromResult<IReadOnlyList<AssetDTO>>(new List<AssetDTO>()));
        return queries;
    }

    private static AssetDTO CreateAssetDto(
        string currencyCode,
        decimal currentValue,
        bool includeInNetWorth = true,
        DateTime? createdAt = null,
        DateOnly? dateSold = null)
    {
        return new AssetDTO
        {
            Id = AssetBuilder.AnAsset().Build().Id.Value,
            Name = "Test Asset",
            AssetTypeId = 1,
            AssetTypeName = "Stock",
            Icon = string.Empty,
            IncludeInNetWorth = includeInNetWorth,
            Visible = true,
            LastPriceUpdateAt = DateTime.UtcNow,
            CreatedAt = createdAt ?? DateTime.UtcNow,
            DisplayOrder = 0,
            CurrentPrice = currentValue,
            CurrentValue = currentValue,
            CurrencyCode = currencyCode,
            IsSold = dateSold.HasValue,
            DateSold = dateSold,
            PreviousVisibility = true
        };
    }

    protected override Task SeedDatabase()
    {
        //initialize demo accounts
        _btcAccount = new BtcAccountBuilder()
        {
            Name = "BTC Account",
            Value = BtcValue.ParseBitcoin(1)
        }.Build();
        _localDatabase.GetAccounts().Insert(_btcAccount);

        _usdAccount = new FiatAccountBuilder()
        {
            Name = "USD Account",
            FiatCurrency = FiatCurrency.Usd,
            Value = FiatValue.New(1000m)
        }.Build();
        _localDatabase.GetAccounts().Insert(_usdAccount);

        _brlAccount = new FiatAccountBuilder()
        {
            Name = "BRL Account",
            FiatCurrency = FiatCurrency.Brl,
            Value = FiatValue.New(1000m)
        }.Build();
        _localDatabase.GetAccounts().Insert(_brlAccount);

        _eurAccount = new FiatAccountBuilder()
        {
            Name = "EUR Account",
            FiatCurrency = FiatCurrency.Eur,
            Value = FiatValue.New(1000m)
        }.Build();
        _localDatabase.GetAccounts().Insert(_eurAccount);

        //feed some fake rates
        PriceDataBuilder.SeedRange(_priceDatabase, new DateTime(2025, 1, 1), new DateTime(2025, 12, 31), 100000m,
            (FiatCurrency.Brl.Code, 5.5m), (FiatCurrency.Eur.Code, 0.75m));

        return base.SeedDatabase();
    }

    [TearDown]
    public void TearDown()
    {
        _localDatabase.GetTransactions().DeleteAll();
    }

    [Test]
    public void Should_Throw_Error_If_No_Transactions_Found()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var allTimeHighReport = new AllTimeHighReport(clock, CreateEmptyAssetQueries());

        Assert.ThrowsAsync<ApplicationException>(() => allTimeHighReport.GetAsync(FiatCurrency.Brl, provider));
    }

    [Test]
    public async Task Should_Get_Incomplete_AllTimeHigh_For_FiatCurrency()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var allTimeHighReport = new AllTimeHighReport(clock, CreateEmptyAssetQueries());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 100m, true)
        }.Build());

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var result = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Currency, Is.EqualTo(FiatCurrency.Brl));
            Assert.That(result.Value.Value, Is.EqualTo(1100m));
            Assert.That(result.Date, Is.EqualTo(new DateOnly(2025, 2, 1)));
            Assert.That(result.HasAccountsWithoutTransactions, Is.True);
        }
    }

    [Test]
    public async Task Should_Get_Complete_AllTimeHigh_For_FiatCurrency()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var allTimeHighReport = new AllTimeHighReport(clock, CreateEmptyAssetQueries());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 100m, true)
        }.Build());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 3, 1),
            TransactionDetails = new FiatDetails(_usdAccount.Id.ToString(), 100m, true)
        }.Build());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 4, 1),
            TransactionDetails = new FiatDetails(_eurAccount.Id.ToString(), 100m, true)
        }.Build());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 5, 1),
            TransactionDetails = new BitcoinDetails(_btcAccount.Id.ToString(), BtcValue.ParseBitcoin(1), true)
        }.Build());

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var result = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Currency, Is.EqualTo(FiatCurrency.Brl));
            Assert.That(result.Value.Value, Is.EqualTo(1115216.67m));
            Assert.That(result.Date, Is.EqualTo(new DateOnly(2025, 5, 1)));
            Assert.That(result.HasAccountsWithoutTransactions, Is.False);
        }
    }

    [Test]
    public async Task Should_Properly_Calculate_AllTimeHigh_For_FiatCurrency_After_Rate_Change()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var allTimeHighReport = new AllTimeHighReport(clock, CreateEmptyAssetQueries());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 100m, true)
        }.Build());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 3, 1),
            TransactionDetails = new FiatDetails(_usdAccount.Id.ToString(), 100m, true)
        }.Build());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 4, 1),
            TransactionDetails = new FiatDetails(_eurAccount.Id.ToString(), 100m, true)
        }.Build());

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 5, 1),
            TransactionDetails = new BitcoinDetails(_btcAccount.Id.ToString(), BtcValue.ParseBitcoin(1), true)
        }.Build());

        //replace one of the btc rates to a higher one
        var dateToReplace = _priceDatabase.GetBitcoinData().FindOne(x => x.Date == new DateTime(2025, 6, 1));
        _priceDatabase.GetBitcoinData().Delete(dateToReplace.Id);
        _priceDatabase.GetBitcoinData().Insert(new BitcoinDataEntity()
        {
            Date = new DateTime(2025, 6, 1),
            Price = 200000m
        });

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var result = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Currency, Is.EqualTo(FiatCurrency.Brl));
            Assert.That(result.Value.Value, Is.EqualTo(2215216.67m));
            Assert.That(result.Date, Is.EqualTo(new DateOnly(2025, 6, 1)));
            Assert.That(result.HasAccountsWithoutTransactions, Is.False);
        }
    }

    [Test]
    public async Task Should_Include_Active_NetWorth_Asset_In_AllTimeHigh()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));

        var assetQueries = Substitute.For<IAssetQueries>();
        assetQueries.GetNetWorthActiveAsync().Returns(Task.FromResult<IReadOnlyList<AssetDTO>>(new List<AssetDTO>
        {
            CreateAssetDto(
                currencyCode: FiatCurrency.Usd.Code,
                currentValue: 1000m,
                includeInNetWorth: true,
                createdAt: new DateTime(2025, 1, 1))
        }));

        var allTimeHighReport = new AllTimeHighReport(clock, assetQueries);

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 100m, true)
        }.Build());

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var result = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Currency, Is.EqualTo(FiatCurrency.Brl));
            // BRL account 1100 + USD asset 1000 converted to BRL at 5.5 = 5500
            Assert.That(result.Value.Value, Is.EqualTo(6600m));
            Assert.That(result.Date, Is.EqualTo(new DateOnly(2025, 2, 1)));
            Assert.That(result.DaysUnderWater, Is.GreaterThan(0));
            Assert.That(result.HasAccountsWithoutTransactions, Is.True);
        }
    }

    [Test]
    public async Task Should_Exclude_NonNetWorth_And_Sold_Assets_From_AllTimeHigh()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));

        var assetQueries = Substitute.For<IAssetQueries>();
        assetQueries.GetNetWorthActiveAsync().Returns(Task.FromResult<IReadOnlyList<AssetDTO>>(new List<AssetDTO>
        {
            CreateAssetDto(
                currencyCode: FiatCurrency.Usd.Code,
                currentValue: 1_000_000m,
                includeInNetWorth: false,
                createdAt: new DateTime(2025, 1, 1)),
            CreateAssetDto(
                currencyCode: FiatCurrency.Usd.Code,
                currentValue: 1_000_000m,
                includeInNetWorth: true,
                createdAt: new DateTime(2025, 1, 1),
                dateSold: new DateOnly(2025, 1, 15))
        }));

        var allTimeHighReport = new AllTimeHighReport(clock, assetQueries);

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 100m, true)
        }.Build());

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var result = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);
        using (Assert.EnterMultipleScope())
        {
            // Only the BRL account transaction contributes; assets are excluded
            Assert.That(result.Value.Value, Is.EqualTo(1100m));
            Assert.That(result.Date, Is.EqualTo(new DateOnly(2025, 2, 1)));
        }
    }

    [Test]
    public async Task Should_Calculate_DaysUnderWater_Based_On_Peak_Date()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var allTimeHighReport = new AllTimeHighReport(clock, CreateEmptyAssetQueries());

        // Peak occurs on the report end date: DaysUnderWater should be zero
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "End date deposit",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 12, 30),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 100m, true)
        }.Build());

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var endDatePeakResult = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);

        _localDatabase.GetTransactions().DeleteAll();

        // Peak occurs earlier: DaysUnderWater should be positive
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Earlier deposit",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 100m, true)
        }.Build());

        provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var earlierPeakResult = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(endDatePeakResult.DaysUnderWater, Is.EqualTo(0));
            Assert.That(earlierPeakResult.DaysUnderWater, Is.EqualTo(332));
        }
    }

    [Test]
    public async Task Should_Handle_Sats_Denominated_Asset()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));

        var assetQueries = Substitute.For<IAssetQueries>();
        assetQueries.GetNetWorthActiveAsync().Returns(Task.FromResult<IReadOnlyList<AssetDTO>>(new List<AssetDTO>
        {
            CreateAssetDto(
                currencyCode: "SATS",
                currentValue: 100_000_000m, // 1 BTC in satoshis
                includeInNetWorth: true,
                createdAt: new DateTime(2025, 1, 1))
        }));

        var allTimeHighReport = new AllTimeHighReport(clock, assetQueries);

        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Test",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 100m, true)
        }.Build());

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var result = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);
        using (Assert.EnterMultipleScope())
        {
            // BRL account 1100 + SATS asset (1 BTC) converted to BRL at 5.5 = 550000
            Assert.That(result.Value.Value, Is.EqualTo(551100m));
            Assert.That(result.Date, Is.EqualTo(new DateOnly(2025, 2, 1)));
        }
    }

    [Test]
    public async Task Should_Guard_NonPositive_Wealth()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var allTimeHighReport = new AllTimeHighReport(clock, CreateEmptyAssetQueries());

        // Zero out all seeded account balances so no positive wealth peak exists
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Zero BRL",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 1000m, false)
        }.Build());
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Zero USD",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_usdAccount.Id.ToString(), 1000m, false)
        }.Build());
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Zero EUR",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_eurAccount.Id.ToString(), 1000m, false)
        }.Build());
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Zero BTC",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new BitcoinDetails(_btcAccount.Id.ToString(), BtcValue.ParseBitcoin(1), false)
        }.Build());

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var result = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Value.Value, Is.EqualTo(0m));
            Assert.That(result.Date, Is.EqualTo(new DateOnly(2025, 12, 30)));
            Assert.That(result.DaysUnderWater, Is.EqualTo(0));
            Assert.That(result.DeclineFromAth, Is.EqualTo(0m));
        }
    }

    [Test]
    public void ApplyLiveWealth_WhenLiveWealthExceedsBaselineAth_SetsNewAthAndClearsDrawdown()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var report = new AllTimeHighReport(clock, CreateEmptyAssetQueries());
        var today = new DateOnly(2025, 12, 31);

        var baseline = new AllTimeHighData(new DateOnly(2025, 6, 1), FiatCurrency.Brl, FiatValue.New(100_000m), -15m)
        {
            HasAccountsWithoutTransactions = true,
            DaysUnderWater = 212,
            MaxDrawdownDate = new DateOnly(2025, 8, 15),
            MaxDrawdownPercent = -25m,
            PostAthMinValue = 75_000m
        };

        var updated = report.ApplyLiveWealth(baseline, 120_000m, today);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(updated.Date, Is.EqualTo(today));
            Assert.That(updated.Currency, Is.EqualTo(FiatCurrency.Brl));
            Assert.That(updated.Value.Value, Is.EqualTo(120_000m));
            Assert.That(updated.DeclineFromAth, Is.EqualTo(0m));
            Assert.That(updated.DaysUnderWater, Is.EqualTo(0));
            Assert.That(updated.MaxDrawdownDate, Is.Null);
            Assert.That(updated.MaxDrawdownPercent, Is.Null);
            Assert.That(updated.PostAthMinValue, Is.Null);
            Assert.That(updated.HasAccountsWithoutTransactions, Is.True);
        }
    }

    [Test]
    public void ApplyLiveWealth_WhenBelowAthAndAbovePostAthMin_UpdatesDaysAndDeclinePreservingMaxDrawdown()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var report = new AllTimeHighReport(clock, CreateEmptyAssetQueries());
        var today = new DateOnly(2025, 12, 31);
        var athDate = new DateOnly(2025, 6, 1);
        var troughDate = new DateOnly(2025, 8, 15);

        var baseline = new AllTimeHighData(athDate, FiatCurrency.Brl, FiatValue.New(100_000m), -15m)
        {
            DaysUnderWater = 212,
            MaxDrawdownDate = troughDate,
            MaxDrawdownPercent = -30m,
            PostAthMinValue = 70_000m
        };

        var updated = report.ApplyLiveWealth(baseline, 85_000m, today);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(updated.Date, Is.EqualTo(athDate));
            Assert.That(updated.Value.Value, Is.EqualTo(100_000m));
            Assert.That(updated.DaysUnderWater, Is.EqualTo(today.DayNumber - athDate.DayNumber));
            Assert.That(updated.DeclineFromAth, Is.EqualTo(-15m));
            Assert.That(updated.MaxDrawdownDate, Is.EqualTo(troughDate));
            Assert.That(updated.MaxDrawdownPercent, Is.EqualTo(-30m));
            Assert.That(updated.PostAthMinValue, Is.EqualTo(70_000m));
        }
    }

    [Test]
    public void ApplyLiveWealth_WhenBelowPostAthMinOrNullPostAthMin_UpdatesMaxDrawdownToToday()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var report = new AllTimeHighReport(clock, CreateEmptyAssetQueries());
        var today = new DateOnly(2025, 12, 31);
        var athDate = new DateOnly(2025, 6, 1);

        var baselineWithTrough = new AllTimeHighData(athDate, FiatCurrency.Brl, FiatValue.New(100_000m), -25m)
        {
            DaysUnderWater = 212,
            MaxDrawdownDate = new DateOnly(2025, 8, 15),
            MaxDrawdownPercent = -30m,
            PostAthMinValue = 70_000m
        };

        var deeperDrawdown = report.ApplyLiveWealth(baselineWithTrough, 60_000m, today);

        var baselineWithoutTrough = new AllTimeHighData(athDate, FiatCurrency.Brl, FiatValue.New(100_000m), 0m)
        {
            DaysUnderWater = 0,
            MaxDrawdownDate = null,
            MaxDrawdownPercent = null,
            PostAthMinValue = null
        };

        var firstDrawdown = report.ApplyLiveWealth(baselineWithoutTrough, 90_000m, today);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deeperDrawdown.DeclineFromAth, Is.EqualTo(-40m));
            Assert.That(deeperDrawdown.MaxDrawdownDate, Is.EqualTo(today));
            Assert.That(deeperDrawdown.MaxDrawdownPercent, Is.EqualTo(-40m));
            Assert.That(deeperDrawdown.PostAthMinValue, Is.EqualTo(60_000m));

            Assert.That(firstDrawdown.DeclineFromAth, Is.EqualTo(-10m));
            Assert.That(firstDrawdown.MaxDrawdownDate, Is.EqualTo(today));
            Assert.That(firstDrawdown.MaxDrawdownPercent, Is.EqualTo(-10m));
            Assert.That(firstDrawdown.PostAthMinValue, Is.EqualTo(90_000m));
        }
    }

    [Test]
    public void ApplyLiveWealth_WhenBaselineAthIsZero_GuardsDivideByZeroAndPromotesPositiveWealth()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var report = new AllTimeHighReport(clock, CreateEmptyAssetQueries());
        var today = new DateOnly(2025, 12, 31);

        var zeroBaseline = new AllTimeHighData(new DateOnly(2025, 12, 30), FiatCurrency.Brl, FiatValue.New(0m), 0m)
        {
            DaysUnderWater = 0
        };

        var withZero = report.ApplyLiveWealth(zeroBaseline, 0m, today);
        var withNegative = report.ApplyLiveWealth(zeroBaseline, -500m, today);
        var withPositive = report.ApplyLiveWealth(zeroBaseline, 1_500m, today);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(withZero, Is.EqualTo(zeroBaseline));
            Assert.That(withNegative, Is.EqualTo(zeroBaseline));

            Assert.That(withPositive.Date, Is.EqualTo(today));
            Assert.That(withPositive.Value.Value, Is.EqualTo(1_500m));
            Assert.That(withPositive.DeclineFromAth, Is.EqualTo(0m));
            Assert.That(withPositive.DaysUnderWater, Is.EqualTo(0));
            Assert.That(withPositive.MaxDrawdownDate, Is.Null);
            Assert.That(withPositive.MaxDrawdownPercent, Is.Null);
            Assert.That(withPositive.PostAthMinValue, Is.Null);
        }
    }

    [Test]
    public async Task GetAsync_WhenDrawdownOccursAfterAth_PopulatesPostAthMinValue()
    {
        var clock = new FakeClock(new DateTime(2025, 12, 31));
        var allTimeHighReport = new AllTimeHighReport(clock, CreateEmptyAssetQueries());

        // Deposit on 2025-02-01 brings BRL account to 1500
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Deposit",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 2, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 500m, true)
        }.Build());

        // Withdrawal on 2025-06-01 drops BRL account to 900 (40% drawdown from 1500)
        _localDatabase.GetTransactions().Insert(new TransactionBuilder()
        {
            Name = "Withdrawal",
            CategoryId = new CategoryId(),
            Date = new DateOnly(2025, 6, 1),
            TransactionDetails = new FiatDetails(_brlAccount.Id.ToString(), 600m, false)
        }.Build());

        var provider = new ReportDataProvider(_priceDatabase, _localDatabase, clock);
        var result = await allTimeHighReport.GetAsync(FiatCurrency.Brl, provider);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Value.Value, Is.EqualTo(1500m));
            Assert.That(result.Date, Is.EqualTo(new DateOnly(2025, 2, 1)));
            Assert.That(result.MaxDrawdownDate, Is.EqualTo(new DateOnly(2025, 6, 1)));
            Assert.That(result.MaxDrawdownPercent, Is.EqualTo(-40m));
            Assert.That(result.PostAthMinValue, Is.EqualTo(900m));
        }
    }
}
