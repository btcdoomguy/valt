using System.Reflection;
using LiteDB;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Valt.Core.Common;
using Valt.Core.Modules.Budget.FixedExpenses;
using Valt.Infra.Crawlers.LivePriceCrawlers;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel.Time;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Categories;
using Valt.Infra.Modules.Budget.Transactions;
using Valt.Infra.Modules.Configuration;
using Valt.Infra.Modules.DataSources.Bitcoin;
using Valt.Infra.Modules.DataSources.Fiat;
using Valt.Infra.Modules.Reports;
using Valt.Tests.Builders;

namespace Valt.Tests.Infrastructure.DataAccess;

[TestFixture]
public class DatabaseOptimizationTests : DatabaseTest
{
    [Test]
    public async Task PriceDatabaseRatesProvider_GetLatestRatesAsync_ReturnsMostRecentRatePerCurrency()
    {
        var day1 = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var day2 = new DateTime(2025, 1, 3, 0, 0, 0, DateTimeKind.Utc);

        PriceDataBuilder.SeedRange(_priceDatabase, day1, day2, 90000m, ("EUR", 0.90m), ("BRL", 5.50m));

        // Insert newer dates with updated rates per currency
        _priceDatabase.GetFiatData().Insert(new FiatDataEntity { Date = new DateTime(2025, 1, 10, 0, 0, 0, DateTimeKind.Utc), Currency = "EUR", Price = 0.95m });
        _priceDatabase.GetFiatData().Insert(new FiatDataEntity { Date = new DateTime(2025, 1, 5, 0, 0, 0, DateTimeKind.Utc), Currency = "EUR", Price = 0.92m });
        _priceDatabase.GetFiatData().Insert(new FiatDataEntity { Date = new DateTime(2025, 1, 8, 0, 0, 0, DateTimeKind.Utc), Currency = "BRL", Price = 6.10m });

        var configManager = Substitute.For<IConfigurationManager>();
        configManager.HasLocalDatabaseOpen.Returns(true);
        configManager.GetAvailableFiatCurrencies().Returns(["USD", "EUR", "BRL"]);

        var provider = new PriceDatabaseRatesProvider(
            _priceDatabase,
            configManager,
            NullLogger<PriceDatabaseRatesProvider>.Instance);

        var result = await provider.GetLatestRatesAsync();

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Fiat.Items, Has.Count.EqualTo(3));

        var eur = result.Fiat.Items.Single(r => r.Currency == FiatCurrency.Eur);
        var brl = result.Fiat.Items.Single(r => r.Currency == FiatCurrency.Brl);
        var usd = result.Fiat.Items.Single(r => r.Currency == FiatCurrency.Usd);

        Assert.That(eur.Price, Is.EqualTo(0.95m));
        Assert.That(brl.Price, Is.EqualTo(6.10m));
        Assert.That(usd.Price, Is.EqualTo(1m));
    }

    [Test]
    public async Task Database_EnsureIndexes_CreatesNewCompoundAndFixedExpenseIndexes()
    {
        var fixedExpense = FixedExpenseBuilder.AFixedExpenseWithCurrency(FiatCurrency.Usd)
            .WithFixedAmountRange(100m, FixedExpensePeriods.Monthly, new DateOnly(2025, 1, 1), 1)
            .BuildDomainObject();
        await _fixedExpenseRepository.SaveFixedExpenseAsync(fixedExpense);

        var localIndexes = await ((LocalDatabase)_localDatabase).ExecuteWithLockAsync(db =>
            db.GetCollection("$indexes")
                .FindAll()
                .Select(d => (Collection: d["collection"].AsString, Name: d["name"].AsString, Expression: d["expression"].AsString))
                .ToList());

        Assert.That(localIndexes, Has.Some.Matches<(string Collection, string Name, string Expression)>(
            i => i.Collection == "budget_fixedexpenserecords" && i.Expression == "$.st"));
        Assert.That(localIndexes, Has.Some.Matches<(string Collection, string Name, string Expression)>(
            i => i.Collection == "budget_fixedexpenses" && i.Expression == "$.enabled"));
        Assert.That(localIndexes, Has.Some.Matches<(string Collection, string Name, string Expression)>(
            i => i.Collection == "budget_fixedexpenses" && i.Expression == "$.catId"));
        Assert.That(localIndexes, Has.Some.Matches<(string Collection, string Name, string Expression)>(
            i => i.Collection == "budget_fixedexpenses" && i.Expression == "$.periodDt"));

        var priceDbField = typeof(PriceDatabase).GetField("_database", BindingFlags.NonPublic | BindingFlags.Instance);
        var underlyingPriceDb = (LiteDatabase)priceDbField!.GetValue(_priceDatabase)!;
        var priceIndexes = underlyingPriceDb.GetCollection("$indexes")
            .Find("collection = 'datasource_fiat'")
            .Select(d => (Name: d["name"].AsString, Expression: d["expression"].AsString))
            .ToList();

        Assert.That(priceIndexes, Has.Some.Matches<(string Name, string Expression)>(
            i => i.Name == "idx_fiat_currency_date"));
    }

    [Test]
    public async Task ReportDataProviderFactory_ConcurrentCreateAsync_CoalescesColdCacheRebuild()
    {
        var accountsCollection = Substitute.For<ILiteCollection<AccountEntity>>();
        accountsCollection.FindAll().Returns(_ =>
        {
            Thread.Sleep(50);
            return Enumerable.Empty<AccountEntity>();
        });

        var categoriesCollection = Substitute.For<ILiteCollection<CategoryEntity>>();
        categoriesCollection.FindAll().Returns(Enumerable.Empty<CategoryEntity>());

        var transactionsCollection = Substitute.For<ILiteCollection<TransactionEntity>>();
        transactionsCollection.FindAll().Returns(Enumerable.Empty<TransactionEntity>());
        transactionsCollection.Count().Returns(0);

        var btcCollection = Substitute.For<ILiteCollection<BitcoinDataEntity>>();
        btcCollection.FindAll().Returns(Enumerable.Empty<BitcoinDataEntity>());

        var fiatCollection = Substitute.For<ILiteCollection<FiatDataEntity>>();
        fiatCollection.FindAll().Returns(Enumerable.Empty<FiatDataEntity>());

        var localDb = Substitute.For<ILocalDatabase>();
        localDb.GetAccounts().Returns(accountsCollection);
        localDb.GetCategories().Returns(categoriesCollection);
        localDb.GetTransactions().Returns(transactionsCollection);

        var priceDb = Substitute.For<IPriceDatabase>();
        priceDb.GetBitcoinData().Returns(btcCollection);
        priceDb.GetFiatData().Returns(fiatCollection);

        var factory = new ReportDataProviderFactory(priceDb, localDb, new Clock());

        var tasks = Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => factory.CreateAsync()))
            .ToArray();

        var providers = await Task.WhenAll(tasks);

        Assert.That(providers.All(p => ReferenceEquals(p, providers[0])), Is.True);
        accountsCollection.Received(1).FindAll();
        categoriesCollection.Received(1).FindAll();
        transactionsCollection.Received(1).FindAll();
        btcCollection.Received(1).FindAll();
        fiatCollection.Received(1).FindAll();
    }

    [Test]
    public async Task ReportDataProviderFactory_InvalidateAndForceRefresh_RebuildsProvider()
    {
        var accountsCollection = Substitute.For<ILiteCollection<AccountEntity>>();
        accountsCollection.FindAll().Returns(Enumerable.Empty<AccountEntity>());

        var categoriesCollection = Substitute.For<ILiteCollection<CategoryEntity>>();
        categoriesCollection.FindAll().Returns(Enumerable.Empty<CategoryEntity>());

        var transactionsCollection = Substitute.For<ILiteCollection<TransactionEntity>>();
        transactionsCollection.FindAll().Returns(Enumerable.Empty<TransactionEntity>());
        transactionsCollection.Count().Returns(0);

        var btcCollection = Substitute.For<ILiteCollection<BitcoinDataEntity>>();
        btcCollection.FindAll().Returns(Enumerable.Empty<BitcoinDataEntity>());

        var fiatCollection = Substitute.For<ILiteCollection<FiatDataEntity>>();
        fiatCollection.FindAll().Returns(Enumerable.Empty<FiatDataEntity>());

        var localDb = Substitute.For<ILocalDatabase>();
        localDb.GetAccounts().Returns(accountsCollection);
        localDb.GetCategories().Returns(categoriesCollection);
        localDb.GetTransactions().Returns(transactionsCollection);

        var priceDb = Substitute.For<IPriceDatabase>();
        priceDb.GetBitcoinData().Returns(btcCollection);
        priceDb.GetFiatData().Returns(fiatCollection);

        var factory = new ReportDataProviderFactory(priceDb, localDb, new Clock());

        var first = await factory.CreateAsync();
        var cached = await factory.CreateAsync();
        Assert.That(cached, Is.SameAs(first));

        factory.Invalidate();
        var afterInvalidate = await factory.CreateAsync();
        Assert.That(afterInvalidate, Is.Not.SameAs(first));

        var afterForceRefresh = await factory.CreateAsync(forceRefresh: true);
        Assert.That(afterForceRefresh, Is.Not.SameAs(afterInvalidate));

        accountsCollection.Received(3).FindAll();
        transactionsCollection.Received(3).FindAll();
    }
}
