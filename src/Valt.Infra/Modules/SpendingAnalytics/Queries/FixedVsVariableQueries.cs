using LiteDB;
using Valt.App.Modules.SpendingAnalytics.Contracts;
using Valt.App.Modules.SpendingAnalytics.DTOs;
using Valt.App.Modules.SpendingAnalytics.Queries;
using Valt.Core.Modules.Budget.FixedExpenses;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Transactions;
using Valt.Infra.Modules.Reports;
using Valt.Infra.Settings;

namespace Valt.Infra.Modules.SpendingAnalytics.Queries;

public class FixedVsVariableQueries : IFixedVsVariableQueries
{
    private readonly ILocalDatabase _localDatabase;
    private readonly IReportDataProviderFactory _reportDataProviderFactory;
    private readonly CurrencySettings _currencySettings;

    public FixedVsVariableQueries(
        ILocalDatabase localDatabase,
        IReportDataProviderFactory reportDataProviderFactory,
        CurrencySettings currencySettings)
    {
        _localDatabase = localDatabase;
        _reportDataProviderFactory = reportDataProviderFactory;
        _currencySettings = currencySettings;
    }

    public async Task<FixedVsVariableDataDto> GetFixedVsVariableAsync(GetFixedVsVariableQuery query)
    {
        var primaryCurrency = _currencySettings.MainFiatCurrency;

        // D-10: when the user has no fixed expenses registered, return the empty-state flag
        if (_localDatabase.GetFixedExpenses().Count() == 0)
        {
            return new FixedVsVariableDataDto
            {
                Months = new List<FixedVsVariableMonthDto>(),
                HasNoFixedExpenses = true,
                PrimaryCurrency = primaryCurrency
            };
        }

        // D-06: collect only Paid records that are bound to an actual transaction
        var paidTransactionIds = _localDatabase.GetFixedExpenseRecords()
            .Query()
            .Where(r => r.FixedExpenseRecordStateId == (int)FixedExpenseRecordState.Paid && r.Transaction != null)
            .ToList()
            .Select(r => r.Transaction!.Id)
            .ToHashSet();

        // Load accounts and apply optional account filter
        var (accountDict, selectedAccountIds, isFiltered) = SpendingQueryHelper.LoadSelectedAccounts(_localDatabase, query.AccountIds);

        var transactionQuery = SpendingQueryHelper.BuildFilteredTransactionQuery(
            _localDatabase,
            query.From,
            query.To,
            query.CategoryIds,
            selectedAccountIds,
            isFiltered);

        transactionQuery = transactionQuery.Where(x =>
            (x.Type == TransactionEntityType.Fiat && x.FromFiatAmount.HasValue && x.FromFiatAmount.Value < 0) ||
            (x.Type == TransactionEntityType.Bitcoin && x.FromSatAmount.HasValue && x.FromSatAmount.Value < 0));

        var transactions = transactionQuery.ToList();

        // Only load ReportDataProvider when at least one transaction requires FX conversion
        var needsConversion = transactions.Any(t =>
            accountDict.TryGetValue(t.FromAccountId, out var acc) &&
            ((t.FromFiatAmount.HasValue && !string.IsNullOrEmpty(acc.Currency) && acc.Currency != primaryCurrency) ||
             (!t.FromFiatAmount.HasValue && t.FromSatAmount.HasValue)));

        IReportDataProvider? provider = needsConversion
            ? await _reportDataProviderFactory.CreateAsync()
            : null;

        // Aggregate per month, splitting fixed vs variable
        var monthlyData = AggregateByMonth(transactions, accountDict, paidTransactionIds, primaryCurrency, provider);

        // Emit every month in the requested range so the chart axis stays consistent
        // even when a month has no transactions (matches BtcDenominatedMetricsQueries).
        var startMonth = new DateOnly(query.From.Year, query.From.Month, 1);
        var endMonth = new DateOnly(query.To.Year, query.To.Month, 1);
        var sortedMonths = new List<FixedVsVariableMonthDto>();
        for (var month = startMonth; month <= endMonth; month = month.AddMonths(1))
        {
            var key = (month.Year, month.Month);
            var (fixedTotal, variableTotal) = monthlyData.TryGetValue(key, out var current)
                ? (current.FixedTotal, current.VariableTotal)
                : (0m, 0m);
            sortedMonths.Add(new FixedVsVariableMonthDto
            {
                Month = month,
                FixedTotal = fixedTotal,
                VariableTotal = variableTotal
            });
        }

        return new FixedVsVariableDataDto
        {
            Months = sortedMonths,
            HasNoFixedExpenses = false,
            PrimaryCurrency = primaryCurrency
        };
    }

    private static Dictionary<(int Year, int Month), (decimal FixedTotal, decimal VariableTotal)> AggregateByMonth(
        List<TransactionEntity> transactions,
        Dictionary<ObjectId, AccountEntity> accountDict,
        HashSet<ObjectId> paidTransactionIds,
        string primaryCurrency,
        IReportDataProvider? provider)
    {
        var monthlyData = new Dictionary<(int Year, int Month), (decimal FixedTotal, decimal VariableTotal)>();

        foreach (var transaction in transactions)
        {
            if (!accountDict.TryGetValue(transaction.FromAccountId, out var account))
                continue;

            var yearMonth = (transaction.Date.Year, transaction.Date.Month);

            if (!monthlyData.ContainsKey(yearMonth))
            {
                monthlyData[yearMonth] = (0m, 0m);
            }

            var current = monthlyData[yearMonth];

            decimal amount;
            string? sourceCurrency;

            if (transaction.FromFiatAmount.HasValue)
            {
                amount = Math.Abs(transaction.FromFiatAmount.Value);
                sourceCurrency = account.Currency;
            }
            else if (transaction.FromSatAmount.HasValue)
            {
                amount = Math.Abs((decimal)transaction.FromSatAmount.Value);
                sourceCurrency = "SATS";
            }
            else
            {
                continue;
            }

            var transactionDate = DateOnly.FromDateTime(transaction.Date.ToUniversalTime());
            var converted = SpendingQueryHelper.ConvertToPrimaryCurrency(amount, sourceCurrency, transactionDate, primaryCurrency, provider);

            if (paidTransactionIds.Contains(transaction.Id))
            {
                current.FixedTotal += converted;
            }
            else
            {
                current.VariableTotal += converted;
            }

            monthlyData[yearMonth] = current;
        }

        return monthlyData;
    }
}
