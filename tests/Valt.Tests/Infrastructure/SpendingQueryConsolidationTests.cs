using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.App.Modules.SpendingEvolution.Queries;
using Valt.Core.Common;
using Valt.Core.Kernel.Factories;
using Valt.Core.Modules.Budget.Categories;
using Valt.Core.Modules.Budget.Transactions;
using Valt.Core.Modules.Budget.Transactions.Details;
using Valt.Infra.Kernel;
using Valt.Infra.Modules.Assets;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Transactions;
using Valt.Infra.Modules.Reports;
using Valt.Infra.Modules.SpendingEvolution.Queries;
using Valt.Infra.Settings;
using Valt.Tests.Builders;

namespace Valt.Tests.Infrastructure;

[TestFixture]
public class SpendingQueryConsolidationTests : DatabaseTest
{
    private AccountEntity _brlAccount = null!;
    private AccountEntity _eurAccount = null!;
    private CategoryId _categoryA = null!;
    private CategoryId _categoryB = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        IdGenerator.Configure(new LiteDbIdProvider());
    }

    protected override Task SeedDatabase()
    {
        _categoryA = IdGenerator.Generate();
        _categoryB = IdGenerator.Generate();

        _brlAccount = new FiatAccountBuilder()
        {
            Name = "BRL Account",
            FiatCurrency = FiatCurrency.Brl,
            Value = FiatValue.New(10000m)
        }.Build();
        _localDatabase.GetAccounts().Insert(_brlAccount);

        _eurAccount = new FiatAccountBuilder()
        {
            Name = "EUR Account",
            FiatCurrency = FiatCurrency.Eur,
            Value = FiatValue.New(5000m)
        }.Build();
        _localDatabase.GetAccounts().Insert(_eurAccount);

        PriceDataBuilder.SeedRange(_priceDatabase, new DateTime(2025, 1, 1), new DateTime(2025, 12, 31), 100000m,
            (FiatCurrency.Brl.Code, 5.5m),
            (FiatCurrency.Eur.Code, 0.75m));

        return base.SeedDatabase();
    }

    [TearDown]
    public void TearDown()
    {
        _localDatabase.GetTransactions().DeleteAll();
    }

    [Test]
    public async Task SpendingEvolution_Filters_By_CategoryIds_And_AccountIds_And_Skips_Provider_When_Primary_Currency_Only()
    {
        AddExpense(_brlAccount, new DateOnly(2025, 1, 15), 300m, _categoryA);
        AddExpense(_brlAccount, new DateOnly(2025, 1, 20), 700m, _categoryB);
        AddExpense(_eurAccount, new DateOnly(2025, 1, 25), 75m, _categoryA);

        var currencySettings = CreateCurrencySettings(FiatCurrency.Brl.Code);
        var factory = Substitute.For<IReportDataProviderFactory>();
        var sut = new SpendingEvolutionQueries(_localDatabase, factory, currencySettings);

        var result = await sut.GetSpendingEvolutionAsync(new GetSpendingEvolutionQuery
        {
            From = new DateOnly(2025, 1, 1),
            To = new DateOnly(2025, 1, 31),
            AccountIds = [_brlAccount.Id.ToString()],
            CategoryIds = [_categoryA.Value]
        });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Months, Has.Count.EqualTo(1));
            Assert.That(result.Months[0].FiatTotal, Is.EqualTo(300m));
            Assert.That(result.Months[0].TransactionCount, Is.EqualTo(1));
        }

        await factory.DidNotReceive().CreateAsync();
    }

    [Test]
    public async Task SpendingEvolution_Skips_Provider_When_Zero_Transactions_Match()
    {
        var currencySettings = CreateCurrencySettings(FiatCurrency.Brl.Code);
        var factory = Substitute.For<IReportDataProviderFactory>();
        var sut = new SpendingEvolutionQueries(_localDatabase, factory, currencySettings);

        var result = await sut.GetSpendingEvolutionAsync(new GetSpendingEvolutionQuery
        {
            From = new DateOnly(2025, 1, 1),
            To = new DateOnly(2025, 1, 31),
            AccountIds = [],
            CategoryIds = []
        });

        Assert.That(result.Months, Is.Empty);
        await factory.DidNotReceive().CreateAsync();
    }

    [Test]
    public async Task SpendingEvolution_Loads_Provider_And_Converts_When_Foreign_Currency_Transaction_Matches()
    {
        // 75 EUR -> 75 / 0.75 = 100 USD -> 100 * 5.5 = 550 BRL
        AddExpense(_eurAccount, new DateOnly(2025, 1, 20), 75m, _categoryA);

        var currencySettings = CreateCurrencySettings(FiatCurrency.Brl.Code);
        var realFactory = new ReportDataProviderFactory(_priceDatabase, _localDatabase, new FakeClock(new DateTime(2025, 12, 31)));
        var factory = Substitute.For<IReportDataProviderFactory>();
        factory.CreateAsync().Returns(_ => realFactory.CreateAsync());

        var sut = new SpendingEvolutionQueries(_localDatabase, factory, currencySettings);

        var result = await sut.GetSpendingEvolutionAsync(new GetSpendingEvolutionQuery
        {
            From = new DateOnly(2025, 1, 1),
            To = new DateOnly(2025, 1, 31),
            AccountIds = [_eurAccount.Id.ToString()],
            CategoryIds = [_categoryA.Value]
        });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Months, Has.Count.EqualTo(1));
            Assert.That(result.Months[0].FiatTotal, Is.EqualTo(550m));
            Assert.That(result.Months[0].TransactionCount, Is.EqualTo(1));
        }

        await factory.Received(1).CreateAsync();
    }

    [Test]
    public async Task WealthSnapshotRepository_GetAllOrderedByDayAsync_Returns_Snapshots_Sorted_Ascending()
    {
        var repository = new WealthSnapshotRepository(_localDatabase);

        await repository.SaveAsync(new WealthSnapshotEntity
        {
            SnapshotDay = new DateOnly(2025, 3, 15),
            SnapshotDateTimeUtc = new DateTime(2025, 3, 15, 12, 0, 0, DateTimeKind.Utc),
            TotalValueInMainCurrency = 300m,
            TotalValueInSats = 300000L,
            MainCurrencyCode = "BRL"
        });
        await repository.SaveAsync(new WealthSnapshotEntity
        {
            SnapshotDay = new DateOnly(2025, 1, 10),
            SnapshotDateTimeUtc = new DateTime(2025, 1, 10, 12, 0, 0, DateTimeKind.Utc),
            TotalValueInMainCurrency = 100m,
            TotalValueInSats = 100000L,
            MainCurrencyCode = "BRL"
        });
        await repository.SaveAsync(new WealthSnapshotEntity
        {
            SnapshotDay = new DateOnly(2025, 2, 20),
            SnapshotDateTimeUtc = new DateTime(2025, 2, 20, 12, 0, 0, DateTimeKind.Utc),
            TotalValueInMainCurrency = 200m,
            TotalValueInSats = 200000L,
            MainCurrencyCode = "BRL"
        });

        var ordered = await repository.GetAllOrderedByDayAsync();

        Assert.That(ordered.Select(x => x.SnapshotDay).ToList(), Is.EqualTo(new[]
        {
            new DateOnly(2025, 1, 10),
            new DateOnly(2025, 2, 20),
            new DateOnly(2025, 3, 15)
        }));
    }

    private CurrencySettings CreateCurrencySettings(string mainCurrency)
    {
        return new CurrencySettings(_localDatabase, Substitute.For<INotificationPublisher>())
        {
            MainFiatCurrency = mainCurrency
        };
    }

    private void AddExpense(AccountEntity account, DateOnly date, decimal amount, CategoryId categoryId)
    {
        var entity = new TransactionBuilder()
        {
            Id = IdGenerator.Generate(),
            CategoryId = categoryId,
            Date = date,
            Name = $"Expense {date}",
            AutoSatAmountDetails = AutoSatAmountDetails.Pending,
            TransactionDetails = new FiatDetails(account.Id.ToString(), amount, false),
            IsExcluded = false
        }.Build();
        _localDatabase.GetTransactions().Insert(entity);
    }
}
