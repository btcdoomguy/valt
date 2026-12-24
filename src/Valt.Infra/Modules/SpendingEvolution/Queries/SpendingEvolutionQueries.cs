using LiteDB;
using Valt.App.Modules.SpendingEvolution.Contracts;
using Valt.App.Modules.SpendingEvolution.DTOs;
using Valt.App.Modules.SpendingEvolution.Queries;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Transactions;
using Valt.Infra.Modules.Reports;
using Valt.Infra.Settings;

namespace Valt.Infra.Modules.SpendingEvolution.Queries;

public class SpendingEvolutionQueries : ISpendingEvolutionQueries
{
    private readonly ILocalDatabase _localDatabase;
    private readonly IReportDataProviderFactory _reportDataProviderFactory;
    private readonly CurrencySettings _currencySettings;

    public SpendingEvolutionQueries(
        ILocalDatabase localDatabase,
        IReportDataProviderFactory reportDataProviderFactory,
        CurrencySettings currencySettings)
    {
        _localDatabase = localDatabase;
        _reportDataProviderFactory = reportDataProviderFactory;
        _currencySettings = currencySettings;
    }

    public async Task<SpendingEvolutionDataDto> GetSpendingEvolutionAsync(GetSpendingEvolutionQuery query)
    {
        var (accountDict, selectedAccountIds, isFiltered) = SpendingQueryHelper.LoadSelectedAccounts(_localDatabase, query.AccountIds);
        var primaryCurrency = _currencySettings.MainFiatCurrency;

        var transactionQuery = SpendingQueryHelper.BuildFilteredTransactionQuery(
            _localDatabase,
            query.From,
            query.To,
            query.CategoryIds,
            selectedAccountIds,
            isFiltered);

        // Include all debit transactions (spending): fiat expenses OR bitcoin expenses with auto-calculated sats
        transactionQuery = transactionQuery.Where(x =>
            (x.FromFiatAmount.HasValue && x.FromFiatAmount.Value < 0) ||
            (x.SatAmount.HasValue && x.FromSatAmount.HasValue && x.FromSatAmount.Value < 0));

        // Execute query - load filtered results into memory
        var transactions = transactionQuery.ToList();

        // Only load ReportDataProvider when at least one matched fiat-debit transaction requires FX conversion
        var needsConversion = transactions.Any(t =>
            t.FromFiatAmount.HasValue &&
            t.FromFiatAmount.Value < 0 &&
            accountDict.TryGetValue(t.FromAccountId, out var acc) &&
            !string.IsNullOrEmpty(acc.Currency) &&
            acc.Currency != primaryCurrency);

        IReportDataProvider? provider = needsConversion
            ? await _reportDataProviderFactory.CreateAsync()
            : null;

        // Aggregate by month
        var monthlyData = AggregateBySum(transactions, accountDict, primaryCurrency, provider);

        // Sort by year and month ascending
        var sortedMonths = monthlyData
            .OrderBy(x => x.Key.Year)
            .ThenBy(x => x.Key.Month)
            .Select(x => new SpendingEvolutionMonthDto
            {
                Month = new DateOnly(x.Key.Year, x.Key.Month, 1),
                FiatTotal = x.Value.FiatTotal,
                SatsTotal = x.Value.SatsTotal,
                TransactionCount = x.Value.TransactionCount
            })
            .ToList();

        return new SpendingEvolutionDataDto
        {
            Months = sortedMonths,
            HasMissingPriceInSats = false,
            PrimaryCurrency = primaryCurrency
        };
    }

    private static Dictionary<(int Year, int Month), (decimal FiatTotal, long SatsTotal, int TransactionCount)> AggregateBySum(
        List<TransactionEntity> transactions,
        Dictionary<ObjectId, AccountEntity> accountDict,
        string primaryCurrency,
        IReportDataProvider? provider)
    {
        var monthlyData = new Dictionary<(int Year, int Month), (decimal FiatTotal, long SatsTotal, int TransactionCount)>();

        foreach (var transaction in transactions)
        {
            if (!accountDict.TryGetValue(transaction.FromAccountId, out var account))
                continue;

            var yearMonth = (transaction.Date.Year, transaction.Date.Month);

            if (!monthlyData.ContainsKey(yearMonth))
            {
                monthlyData[yearMonth] = (0m, 0L, 0);
            }

            var current = monthlyData[yearMonth];

            // Process fiat amount
            if (transaction.FromFiatAmount.HasValue && transaction.FromFiatAmount.Value < 0)
            {
                var absoluteFiat = Math.Abs(transaction.FromFiatAmount.Value);
                var transactionDate = DateOnly.FromDateTime(transaction.Date.ToUniversalTime());
                var convertedFiat = SpendingQueryHelper.ConvertToPrimaryCurrency(absoluteFiat, account.Currency, transactionDate, primaryCurrency, provider);
                current.FiatTotal += convertedFiat;
            }

            // Process auto-calculated sat amount (from AutoSatAmountDetails) only if available
            if (transaction.SatAmount.HasValue)
            {
                var absoluteSats = Math.Abs(transaction.SatAmount.Value);
                current.SatsTotal += absoluteSats;
            }

            current.TransactionCount++;
            monthlyData[yearMonth] = current;
        }

        return monthlyData;
    }
}
