using LiteDB;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Transactions;

namespace Valt.Infra.Modules.Reports;

internal static class SpendingQueryHelper
{
    public static (Dictionary<ObjectId, AccountEntity> AccountDict, List<ObjectId> SelectedAccountIds, bool IsFiltered)
        LoadSelectedAccounts(ILocalDatabase db, string[] accountIds)
    {
        var allAccountsList = db.GetAccounts().FindAll().ToList();
        var isFiltered = accountIds.Length > 0;
        var selectedAccountIds = isFiltered
            ? accountIds.Select(id => new ObjectId(id)).ToList()
            : allAccountsList.Select(a => a.Id).ToList();

        var selectedSet = selectedAccountIds.ToHashSet();
        var accountDict = allAccountsList
            .Where(a => selectedSet.Contains(a.Id))
            .ToDictionary(a => a.Id);

        return (accountDict, selectedAccountIds, isFiltered);
    }

    public static ILiteQueryable<TransactionEntity> BuildFilteredTransactionQuery(
        ILocalDatabase db,
        DateOnly from,
        DateOnly to,
        string[] categoryIds,
        IReadOnlyCollection<ObjectId> selectedAccountIds,
        bool filterByAccounts)
    {
        var transactionQuery = db.GetTransactions().Query();

        var fromDate = from.ToValtDateTime();
        var toDate = to.ToValtDateTime();
        transactionQuery = transactionQuery.Where(x => x.Date >= fromDate && x.Date <= toDate);

        // Excluded transactions never count toward spending analytics.
        // WARNING: never negate the bool here (e.g. "!" operator) — LiteDB's
        // LinqExpressionVisitor translates bool negation to ($.excl = false), and legacy
        // documents lacking the excl field read as NULL, so NULL = false silently drops them.
        // "!=" keeps missing (NULL != true) and explicit-false rows while dropping only excl: true.
        transactionQuery = transactionQuery.Where(x => x.IsExcluded != true);

        if (categoryIds.Length > 0)
        {
            var categoryObjectIds = categoryIds.Select(id => new ObjectId(id)).ToList();
            transactionQuery = transactionQuery.Where(x => categoryObjectIds.Contains(x.CategoryId));
        }

        if (filterByAccounts)
        {
            transactionQuery = transactionQuery.Where(x => selectedAccountIds.Contains(x.FromAccountId));
        }

        return transactionQuery;
    }

    public static decimal ConvertToPrimaryCurrency(
        decimal amount,
        string? sourceCurrency,
        DateOnly date,
        string targetCurrency,
        IReportDataProvider? provider)
    {
        if (provider is null || string.IsNullOrEmpty(sourceCurrency) || sourceCurrency == targetCurrency)
            return amount;

        try
        {
            return HistoricalRateConverter.ConvertToFiat(amount, sourceCurrency, targetCurrency, date, provider);
        }
        catch
        {
            // If conversion fails, return original amount
            return amount;
        }
    }
}
