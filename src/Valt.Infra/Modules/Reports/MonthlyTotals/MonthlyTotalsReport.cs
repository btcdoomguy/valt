using LiteDB;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Valt.Core.Common;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Infra.DataAccess;
using Valt.Infra.Modules.Assets;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Transactions;

namespace Valt.Infra.Modules.Reports.MonthlyTotals;

internal class MonthlyTotalsReport : IMonthlyTotalsReport
{
    private readonly IClock _clock;
    private readonly ILogger<MonthlyTotalsReport> _logger;
    private readonly IWealthSnapshotRepository _wealthSnapshotRepository;

    [ActivatorUtilitiesConstructor]
    public MonthlyTotalsReport(IClock clock, ILogger<MonthlyTotalsReport> logger, IWealthSnapshotRepository wealthSnapshotRepository)
    {
        _clock = clock;
        _logger = logger;
        _wealthSnapshotRepository = wealthSnapshotRepository;
    }

    internal MonthlyTotalsReport(IClock clock, ILogger<MonthlyTotalsReport> logger, ILocalDatabase localDatabase)
        : this(clock, logger, new WealthSnapshotRepository(localDatabase))
    {
    }

    public async Task<MonthlyTotalsData> GetAsync(
        DateOnly baseDate,
        DateOnlyRange displayRange,
        FiatCurrency currency,
        IReportDataProvider provider,
        IReadOnlySet<string>? excludedCategoryIds = null)
    {
        if (provider.AllTransactions.Count == 0)
        {
            throw new ApplicationException("No transactions found");
        }

        var displayRangeEnd = displayRange.End;
        var currentDate = _clock.GetCurrentLocalDate();
        var maxDate = displayRangeEnd < currentDate ? displayRangeEnd : currentDate;

        var snapshots = await _wealthSnapshotRepository.GetAllOrderedByDayAsync();
        var calculator = new Calculator(currency, provider, provider.MinTransactionDate, maxDate, displayRange, excludedCategoryIds, snapshots);

        try
        {
            return calculator.Calculate();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while calculating monthly totals");
            throw;
        }
    }

    private class Calculator
    {
        private const decimal SatoshisPerBitcoin = 100_000_000m;

        private readonly FiatCurrency _currency;
        private readonly IReportDataProvider _provider;
        private readonly DateOnly _startDate;
        private readonly DateOnly _endDate;
        private readonly DateOnlyRange _displayRange;
        private readonly IReadOnlySet<string>? _excludedCategoryIds;
        private readonly IReadOnlyList<WealthSnapshotEntity> _snapshots;

        public Calculator(
            FiatCurrency currency,
            IReportDataProvider provider,
            DateOnly startDate,
            DateOnly endDate,
            DateOnlyRange displayRange,
            IReadOnlySet<string>? excludedCategoryIds = null,
            IReadOnlyList<WealthSnapshotEntity>? snapshots = null)
        {
            _currency = currency;
            _provider = provider;
            _startDate = startDate;
            _endDate = endDate;
            _displayRange = displayRange;
            _excludedCategoryIds = excludedCategoryIds;
            _snapshots = snapshots ?? [];
        }

        public MonthlyTotalsData Calculate()
        {
            var monthlyTotals = new Dictionary<DateOnly, MonthlyTotal>();
            var emissionDates = new Dictionary<DateOnly, DateOnly>();
            var accountBalances = new Dictionary<ObjectId, decimal>();
            var bitcoinDailyTotal = 0m;
            var accountIncomes = new Dictionary<ObjectId, decimal>();
            var accountExpenses = new Dictionary<ObjectId, decimal>();
            var accountBitcoinPurchases = new Dictionary<ObjectId, decimal>();
            var accountBitcoinSales = new Dictionary<ObjectId, decimal>();

            var currentDate = _startDate.AddDays(-1);
            while (currentDate < _endDate)
            {
                currentDate = currentDate.AddDays(1);

                _provider.AccountsByDate.TryGetValue(currentDate, out var accountsForDate);
                _provider.TransactionsByDate.TryGetValue(currentDate, out var transactionsForDate);

                if (accountsForDate is not null && transactionsForDate is not null)
                {
                    foreach (var accountId in accountsForDate)
                    {
                        var account = _provider.Accounts[accountId];
                        InitializeAccountTotalsIfNeeded(account, accountBalances, ref bitcoinDailyTotal, accountIncomes,
                            accountExpenses, accountBitcoinPurchases, accountBitcoinSales);

                        var fromTransactions = transactionsForDate.Where(x => x.FromAccountId == accountId);
                        var toTransactions = transactionsForDate.Where(x => x.ToAccountId == accountId);

                        if (account.AccountEntityType == AccountEntityType.Bitcoin)
                        {
                            UpdateBitcoinAccountTotals(accountBalances, ref bitcoinDailyTotal, accountIncomes,
                                accountExpenses, accountBitcoinPurchases, accountBitcoinSales, accountId,
                                fromTransactions,
                                toTransactions);
                        }
                        else
                        {
                            UpdateFiatAccountTotals(accountBalances, accountIncomes, accountExpenses, accountId,
                                fromTransactions, toTransactions);
                        }
                    }
                }

                if (!IsEndOfMonth(currentDate) && currentDate != _endDate)
                    continue;

                var monthlyData = CalculateMonthlyData(currentDate, accountBalances, accountIncomes,
                    accountExpenses, accountBitcoinPurchases, accountBitcoinSales, ref bitcoinDailyTotal);
                var monthYear = new DateOnly(currentDate.Year, currentDate.Month, 1);
                monthlyTotals[monthYear] = monthlyData;
                emissionDates[monthYear] = currentDate;

                ResetMonthlyChanges(accountIncomes, accountExpenses, accountBitcoinPurchases, accountBitcoinSales);
            }

            var resultItems = BuildResultItems(monthlyTotals, emissionDates);
            var filteredItems = resultItems
                .Where(x => x.MonthYear >= _displayRange.Start && x.MonthYear <= _displayRange.End).ToList();
            var totals = BuildTotals(filteredItems);

            return new MonthlyTotalsData
            {
                MainCurrency = _currency,
                Items = filteredItems,
                Total = totals
            };
        }


        private static void InitializeAccountTotalsIfNeeded(
            AccountEntity account,
            Dictionary<ObjectId, decimal> accountBalances,
            ref decimal bitcoinDailyTotal,
            Dictionary<ObjectId, decimal> accountIncomes,
            Dictionary<ObjectId, decimal> accountExpenses,
            Dictionary<ObjectId, decimal> accountBitcoinPurchases,
            Dictionary<ObjectId, decimal> accountBitcoinSales)
        {
            var accountId = account.Id;

            if (!accountBalances.ContainsKey(accountId))
            {
                var initialBalance = account.AccountEntityType == AccountEntityType.Fiat
                    ? account.InitialAmount
                    : account.InitialAmount / SatoshisPerBitcoin;

                accountBalances[accountId] = initialBalance;

                if (account.AccountEntityType == AccountEntityType.Bitcoin)
                {
                    bitcoinDailyTotal += initialBalance;
                }
            }

            accountIncomes.TryAdd(accountId, 0);
            accountExpenses.TryAdd(accountId, 0);
            accountBitcoinPurchases.TryAdd(accountId, 0);
            accountBitcoinSales.TryAdd(accountId, 0);
        }

        private void UpdateBitcoinAccountTotals(
            Dictionary<ObjectId, decimal> accountBalances,
            ref decimal bitcoinDailyTotal,
            Dictionary<ObjectId, decimal> accountIncomes,
            Dictionary<ObjectId, decimal> accountExpenses,
            Dictionary<ObjectId, decimal> accountBitcoinPurchases,
            Dictionary<ObjectId, decimal> accountBitcoinSales,
            ObjectId accountId,
            IEnumerable<TransactionEntity> fromTransactions,
            IEnumerable<TransactionEntity> toTransactions)
        {
            // Single-pass aggregation for fromTransactions to avoid multiple iterations
            var fromBalanceChange = 0m;
            var income = 0m;
            var expense = 0m;
            var sale = 0m;

            foreach (var tx in fromTransactions)
            {
                var satAmount = tx.FromSatAmount.GetValueOrDefault() / SatoshisPerBitcoin;
                fromBalanceChange += satAmount;

                // Check if category is excluded or transaction flagged (only for income/expense tracking, not balance)
                var isExcluded = tx.IsExcluded || (_excludedCategoryIds is not null && tx.CategoryId is not null &&
                                 _excludedCategoryIds.Contains(tx.CategoryId.ToString()));

                if (tx.Type == TransactionEntityType.Bitcoin && !isExcluded)
                {
                    if (tx.FromSatAmount > 0)
                        income += satAmount;
                    else if (tx.FromSatAmount < 0)
                        expense += satAmount;
                }
                else if (tx.Type == TransactionEntityType.BitcoinToFiat && tx.FromSatAmount < 0)
                {
                    sale += satAmount;
                }
            }

            // Single-pass aggregation for toTransactions
            var toBalanceChange = 0m;
            var purchase = 0m;

            foreach (var tx in toTransactions)
            {
                var satAmount = tx.ToSatAmount.GetValueOrDefault() / SatoshisPerBitcoin;
                toBalanceChange += satAmount;

                if (tx.Type == TransactionEntityType.FiatToBitcoin && tx.ToSatAmount > 0)
                {
                    purchase += satAmount;
                }
            }

            var balanceChange = fromBalanceChange + toBalanceChange;
            accountBalances[accountId] += balanceChange;
            bitcoinDailyTotal += balanceChange;

            accountIncomes[accountId] += income;
            accountExpenses[accountId] += expense;
            accountBitcoinPurchases[accountId] += purchase;
            accountBitcoinSales[accountId] += sale;
        }

        private void UpdateFiatAccountTotals(
            Dictionary<ObjectId, decimal> accountBalances,
            Dictionary<ObjectId, decimal> accountIncomes,
            Dictionary<ObjectId, decimal> accountExpenses,
            ObjectId accountId,
            IEnumerable<TransactionEntity> fromTransactions,
            IEnumerable<TransactionEntity> toTransactions)
        {
            // Single-pass aggregation for fromTransactions
            var fromBalanceChange = 0m;
            var income = 0m;
            var expense = 0m;

            foreach (var tx in fromTransactions)
            {
                var fiatAmount = tx.FromFiatAmount.GetValueOrDefault();
                fromBalanceChange += fiatAmount;

                if (tx.Type == TransactionEntityType.Fiat)
                {
                    // Check if category is excluded or transaction flagged (only for income/expense tracking, not balance)
                    var isExcluded = tx.IsExcluded || (_excludedCategoryIds is not null && tx.CategoryId is not null &&
                                     _excludedCategoryIds.Contains(tx.CategoryId.ToString()));

                    if (!isExcluded)
                    {
                        if (tx.FromFiatAmount > 0)
                            income += fiatAmount;
                        else if (tx.FromFiatAmount < 0)
                            expense += fiatAmount;
                    }
                }
            }

            // Single-pass for toTransactions
            var toBalanceChange = 0m;
            foreach (var tx in toTransactions)
            {
                toBalanceChange += tx.ToFiatAmount.GetValueOrDefault();
            }

            accountBalances[accountId] += fromBalanceChange + toBalanceChange;
            accountIncomes[accountId] += income;
            accountExpenses[accountId] += expense;
        }

        private MonthlyTotal CalculateMonthlyData(
            DateOnly currentDate,
            Dictionary<ObjectId, decimal> accountBalances,
            Dictionary<ObjectId, decimal> accountIncomes,
            Dictionary<ObjectId, decimal> accountExpenses,
            Dictionary<ObjectId, decimal> accountBitcoinPurchases,
            Dictionary<ObjectId, decimal> accountBitcoinSales,
            ref decimal bitcoinDailyTotal)
        {
            var fiatTotal = 0m;
            var incomeTotal = 0m;
            var expenseTotal = 0m;
            var bitcoinIncomeTotal = 0m;
            var bitcoinExpenseTotal = 0m;
            var bitcoinPurchaseTotal = 0m;
            var bitcoinSaleTotal = 0m;
            var allIncomeInFiat = 0m;
            var allExpensesInFiat = 0m;

            foreach (var account in _provider.Accounts.Values)
            {
                var accountId = account.Id;
                if (!accountBalances.ContainsKey(accountId))
                {
                    continue;
                }

                if (account.AccountEntityType == AccountEntityType.Bitcoin)
                {
                    var usdBitcoinPrice = _provider.GetUsdBitcoinPriceAt(currentDate);
                    fiatTotal += _provider.GetFiatRateAt(currentDate, _currency) * (accountBalances[accountId] * usdBitcoinPrice);

                    bitcoinIncomeTotal += accountIncomes[accountId];
                    bitcoinExpenseTotal += accountExpenses[accountId];
                    bitcoinPurchaseTotal += accountBitcoinPurchases[accountId];
                    bitcoinSaleTotal += accountBitcoinSales[accountId];
                    allIncomeInFiat += _provider.GetFiatRateAt(currentDate, _currency) * (accountIncomes[accountId] * usdBitcoinPrice);
                    allExpensesInFiat += _provider.GetFiatRateAt(currentDate, _currency) * (accountExpenses[accountId] * usdBitcoinPrice);
                }
                else
                {
                    var accountCurrency = FiatCurrency.GetFromCode(account.Currency!);
                    var accountRateToUsd = _provider.GetFiatRateAt(currentDate, accountCurrency);

                    if (account.Currency == _currency.Code)
                    {
                        fiatTotal += accountBalances[accountId];
                        incomeTotal += accountIncomes[accountId];
                        expenseTotal += accountExpenses[accountId];
                        allIncomeInFiat += accountIncomes[accountId];
                        allExpensesInFiat += accountExpenses[accountId];
                    }
                    else
                    {
                        var convertedBalance = accountBalances[accountId] / accountRateToUsd;
                        fiatTotal += _provider.GetFiatRateAt(currentDate, _currency) * convertedBalance;

                        incomeTotal += _provider.GetFiatRateAt(currentDate, _currency) *
                                       (accountIncomes[accountId] / accountRateToUsd);
                        expenseTotal += _provider.GetFiatRateAt(currentDate, _currency) *
                                        (accountExpenses[accountId] / accountRateToUsd);
                        allIncomeInFiat += _provider.GetFiatRateAt(currentDate, _currency) *
                                           (accountIncomes[accountId] / accountRateToUsd);
                        allExpensesInFiat += _provider.GetFiatRateAt(currentDate, _currency) *
                                             (accountExpenses[accountId] / accountRateToUsd);
                    }
                }
            }

            return new MonthlyTotal(
                Math.Round(fiatTotal, 2),
                bitcoinDailyTotal,
                Math.Round(incomeTotal, 2),
                Math.Round(expenseTotal, 2),
                bitcoinIncomeTotal,
                bitcoinExpenseTotal,
                bitcoinPurchaseTotal,
                bitcoinSaleTotal,
                Math.Round(allIncomeInFiat, 2),
                Math.Round(allExpensesInFiat, 2));
        }

        private static void ResetMonthlyChanges(
            Dictionary<ObjectId, decimal> accountIncomes,
            Dictionary<ObjectId, decimal> accountExpenses,
            Dictionary<ObjectId, decimal> accountBitcoinPurchases,
            Dictionary<ObjectId, decimal> accountBitcoinSales)
        {
            // Clear and recreate to avoid Keys.ToList() allocation
            // Using simple foreach on Keys is safe when we set values, not add/remove
            foreach (var key in accountIncomes.Keys)
            {
                accountIncomes[key] = 0;
            }

            foreach (var key in accountExpenses.Keys)
            {
                accountExpenses[key] = 0;
            }

            foreach (var key in accountBitcoinPurchases.Keys)
            {
                accountBitcoinPurchases[key] = 0;
            }

            foreach (var key in accountBitcoinSales.Keys)
            {
                accountBitcoinSales[key] = 0;
            }
        }

        private List<MonthlyTotalsData.Item> BuildResultItems(
            Dictionary<DateOnly, MonthlyTotal> monthlyTotals,
            Dictionary<DateOnly, DateOnly> emissionDates)
        {
            // Percentage changes are computed on the asset-inclusive Total Wealth basis: each
            // side of a comparison is the month's fiat/bitcoin balance PLUS the latest wealth
            // snapshot at that point, resolved via the same FindLatestSnapshot helper the
            // Assets column uses — so the % columns can never disagree with the Total Wealth
            // column beside them. A missing snapshot contributes 0 assets to that side (the
            // Assets column's own documented fallback). A missing previous month/year in the
            // data still yields 0% (there is nothing to compare against).
            return monthlyTotals.Select(monthly =>
            {
                var previousMonthKey = monthly.Key.AddMonths(-1);
                var previousYearKey = new DateOnly(monthly.Key.Year - 1, 12, 1);

                var currentSnapshot = FindLatestSnapshot(emissionDates[monthly.Key]);

                var btcMonthlyChange = 0m;
                var fiatMonthlyChange = 0m;
                if (monthlyTotals.TryGetValue(previousMonthKey, out var previousMonth))
                {
                    var previousMonthSnapshot = FindLatestSnapshot(emissionDates[previousMonthKey]);
                    btcMonthlyChange = FinancialCalculator.CalculateImprovementPercentage(
                        previousMonth.Bitcoin + (previousMonthSnapshot?.TotalValueInSats ?? 0L) / SatoshisPerBitcoin,
                        monthly.Value.Bitcoin + (currentSnapshot?.TotalValueInSats ?? 0L) / SatoshisPerBitcoin);
                    fiatMonthlyChange = FinancialCalculator.CalculateImprovementPercentage(
                        previousMonth.Fiat + (previousMonthSnapshot?.TotalValueInMainCurrency ?? 0m),
                        monthly.Value.Fiat + (currentSnapshot?.TotalValueInMainCurrency ?? 0m));
                }

                var btcYearlyChange = 0m;
                var fiatYearlyChange = 0m;
                if (monthlyTotals.TryGetValue(previousYearKey, out var previousYear))
                {
                    var previousYearSnapshot = FindLatestSnapshot(emissionDates[previousYearKey]);
                    btcYearlyChange = FinancialCalculator.CalculateImprovementPercentage(
                        previousYear.Bitcoin + (previousYearSnapshot?.TotalValueInSats ?? 0L) / SatoshisPerBitcoin,
                        monthly.Value.Bitcoin + (currentSnapshot?.TotalValueInSats ?? 0L) / SatoshisPerBitcoin);
                    fiatYearlyChange = FinancialCalculator.CalculateImprovementPercentage(
                        previousYear.Fiat + (previousYearSnapshot?.TotalValueInMainCurrency ?? 0m),
                        monthly.Value.Fiat + (currentSnapshot?.TotalValueInMainCurrency ?? 0m));
                }

                return new MonthlyTotalsData.Item
                {
                    MonthYear = monthly.Key,
                    BtcTotal = monthly.Value.Bitcoin,
                    BtcMonthlyChange = btcMonthlyChange,
                    BtcYearlyChange = btcYearlyChange,
                    FiatTotal = monthly.Value.Fiat,
                    FiatMonthlyChange = fiatMonthlyChange,
                    FiatYearlyChange = fiatYearlyChange,
                    BitcoinExpenses = monthly.Value.BitcoinExpense,
                    BitcoinIncome = monthly.Value.BitcoinIncome,
                    BitcoinPurchased = monthly.Value.BitcoinPurchased,
                    BitcoinSold = monthly.Value.BitcoinSold,
                    Income = monthly.Value.Income,
                    Expenses = monthly.Value.Expenses,
                    AllExpensesInFiat = monthly.Value.AllExpensesInFiat,
                    AllIncomeInFiat = monthly.Value.AllIncomeInFiat,
                    AssetsTotalFiat = currentSnapshot?.TotalValueInMainCurrency ?? 0m,
                    AssetsTotalSats = currentSnapshot?.TotalValueInSats ?? 0L
                };
            }).ToList();
        }

        /// <summary>
        /// Latest wealth snapshot with SnapshotDay ≤ the given period-end emission date whose
        /// stored currency matches the report currency. Snapshots only ever hold values computed
        /// in the main currency at write time, so a currency-mismatched snapshot must not be
        /// joined (Pitfall 2). Returns null when no snapshot qualifies — callers fall back to 0.
        /// </summary>
        private WealthSnapshotEntity? FindLatestSnapshot(DateOnly periodEndDate)
        {
            WealthSnapshotEntity? latest = null;
            foreach (var snapshot in _snapshots)
            {
                if (snapshot.SnapshotDay > periodEndDate)
                    break; // _snapshots is ordered by SnapshotDay ascending

                if (!string.Equals(snapshot.MainCurrencyCode, _currency.Code, StringComparison.OrdinalIgnoreCase))
                    continue;

                latest = snapshot;
            }
            return latest;
        }


        private MonthlyTotalsData.Totals BuildTotals(List<MonthlyTotalsData.Item> resultItems)
        {
            return new MonthlyTotalsData.Totals()
            {
                BitcoinExpenses = resultItems.Sum(x => x.BitcoinExpenses),
                BitcoinIncome = resultItems.Sum(x => x.BitcoinIncome),
                BitcoinPurchased = resultItems.Sum(x => x.BitcoinPurchased),
                BitcoinSold = resultItems.Sum(x => x.BitcoinSold),
                Income = resultItems.Sum(x => x.Income),
                Expenses = resultItems.Sum(x => x.Expenses),
                AllExpensesInFiat = resultItems.Sum(x => x.AllExpensesInFiat),
                AllIncomeInFiat = resultItems.Sum(x => x.AllIncomeInFiat)
            };
        }

        private static bool IsEndOfMonth(DateOnly date)
        {
            return date.Day == DateTime.DaysInMonth(date.Year, date.Month);
        }
    }

    private record MonthlyTotal(
        decimal Fiat,
        decimal Bitcoin,
        decimal Income,
        decimal Expenses,
        decimal BitcoinIncome,
        decimal BitcoinExpense,
        decimal BitcoinPurchased,
        decimal BitcoinSold,
        decimal AllIncomeInFiat,
        decimal AllExpensesInFiat);
}
