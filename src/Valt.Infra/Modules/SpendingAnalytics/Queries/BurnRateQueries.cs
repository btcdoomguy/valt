using LiteDB;
using Valt.App.Modules.SpendingAnalytics.Contracts;
using Valt.App.Modules.SpendingAnalytics.DTOs;
using Valt.App.Modules.SpendingAnalytics.Queries;
using Valt.Core.Common;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Infra.Modules.Budget.Transactions;
using Valt.Infra.Modules.Reports;
using Valt.Infra.Modules.Reports.MonthlyTotals;
using Valt.Infra.Modules.Reports.Statistics;
using Valt.Infra.Settings;

namespace Valt.Infra.Modules.SpendingAnalytics.Queries;

public class BurnRateQueries : IBurnRateQueries
{
    private readonly IReportDataProviderFactory _reportDataProviderFactory;
    private readonly IMonthlyTotalsReport _monthlyTotalsReport;
    private readonly IStatisticsReport _statisticsReport;
    private readonly IClock _clock;
    private readonly CurrencySettings _currencySettings;
    private readonly Lock _cacheLock = new();
    private CachedBaseline? _cachedBaseline;

    private sealed record CachedBaseline(
        IReportDataProvider RawProvider,
        DateOnly Today,
        string CurrencyCode,
        string AccountsKey,
        string CategoriesKey,
        decimal PriorDaysMtdSpend,
        decimal MedianMonthlyExpenses);

    public BurnRateQueries(
        IReportDataProviderFactory reportDataProviderFactory,
        IMonthlyTotalsReport monthlyTotalsReport,
        IStatisticsReport statisticsReport,
        IClock clock,
        CurrencySettings currencySettings)
    {
        _reportDataProviderFactory = reportDataProviderFactory;
        _monthlyTotalsReport = monthlyTotalsReport;
        _statisticsReport = statisticsReport;
        _clock = clock;
        _currencySettings = currencySettings;
    }

    public async Task<BurnRateDataDto> GetBurnRateAsync(GetBurnRateQuery query)
    {
        var currency = FiatCurrency.GetFromCode(_currencySettings.MainFiatCurrency);
        var rawProvider = await _reportDataProviderFactory.CreateAsync();
        var today = _clock.GetCurrentLocalDate();

        var emptyDto = new BurnRateDataDto
        {
            HasData = false,
            SpentSoFar = 0m,
            AvgDailySpend = 0m,
            ProjectedMonthEnd = null,
            MedianMonthlyExpenses = 0m,
            VsMedianPercent = null,
            DayOfMonth = today.Day,
            PrimaryCurrency = currency.Code
        };

        if (rawProvider.AllTransactions.Count == 0)
        {
            return emptyDto;
        }

        IReportDataProvider filteredProvider = query.AccountIds.Length > 0
            ? new AccountFilteredReportDataProvider(
                rawProvider,
                query.AccountIds.Select(id => new ObjectId(id)))
            : rawProvider;

        if (filteredProvider.AllTransactions.Count == 0)
        {
            return emptyDto;
        }

        try
        {
            var excludedCategoryIds = GetExcludedCategoryIds(query, filteredProvider);
            var accountsKey = string.Join(",", query.AccountIds.OrderBy(x => x, StringComparer.Ordinal));
            var categoriesKey = string.Join(",", query.CategoryIds.OrderBy(x => x, StringComparer.Ordinal));

            CachedBaseline? cached;
            lock (_cacheLock)
            {
                cached = _cachedBaseline;
            }

            decimal priorDaysMtdSpend;
            decimal median;

            if (cached is not null &&
                ReferenceEquals(cached.RawProvider, rawProvider) &&
                cached.Today == today &&
                cached.CurrencyCode == currency.Code &&
                cached.AccountsKey == accountsKey &&
                cached.CategoriesKey == categoriesKey)
            {
                priorDaysMtdSpend = cached.PriorDaysMtdSpend;
                median = cached.MedianMonthlyExpenses;
            }
            else
            {
                if (today.Day > 1)
                {
                    var priorEnd = today.AddDays(-1);
                    var priorRange = new DateOnlyRange(new DateOnly(today.Year, today.Month, 1), priorEnd);
                    var priorMtd = await _monthlyTotalsReport.GetAsync(priorEnd, priorRange, currency, filteredProvider, excludedCategoryIds);
                    priorDaysMtdSpend = Math.Abs(priorMtd.Total.AllExpensesInFiat);
                }
                else
                {
                    priorDaysMtdSpend = 0m;
                }

                var stats = await _statisticsReport.GetAsync(currency, query.CurrentWealthInFiat, filteredProvider, excludedCategoryIds);
                median = stats.MedianMonthlyExpenses.Value;

                lock (_cacheLock)
                {
                    _cachedBaseline = new CachedBaseline(
                        rawProvider,
                        today,
                        currency.Code,
                        accountsKey,
                        categoriesKey,
                        priorDaysMtdSpend,
                        median);
                }
            }

            IReportDataProvider liveProvider = query.LiveBtcPriceUsd is > 0 || query.LiveFiatRates is { Count: > 0 }
                ? new LiveRateReportDataProvider(
                    filteredProvider,
                    today,
                    query.LiveBtcPriceUsd,
                    query.LiveFiatRates)
                : filteredProvider;

            var todaySpend = CalculateTodaySpend(liveProvider, today, currency, excludedCategoryIds);
            var spentMtd = priorDaysMtdSpend + todaySpend;

            if (spentMtd == 0)
            {
                return emptyDto;
            }

            var avgDaily = spentMtd / today.Day;
            var daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
            decimal? projected = today.Day >= 5 ? avgDaily * daysInMonth : null;

            decimal? vsMedian = projected.HasValue && median > 0
                ? Math.Round((projected.Value - median) / median * 100, 2)
                : null;

            var monthlyBurn = projected ?? (avgDaily * daysInMonth);
            decimal? runwayMonths = query.CurrentWealthInFiat > 0 && monthlyBurn > 0
                ? Math.Round(query.CurrentWealthInFiat / monthlyBurn, 1)
                : null;

            return new BurnRateDataDto
            {
                HasData = true,
                SpentSoFar = spentMtd,
                AvgDailySpend = avgDaily,
                ProjectedMonthEnd = projected,
                MedianMonthlyExpenses = median,
                VsMedianPercent = vsMedian,
                DayOfMonth = today.Day,
                PrimaryCurrency = currency.Code,
                RunwayMonths = runwayMonths
            };
        }
        catch (ApplicationException)
        {
            return emptyDto;
        }
    }

    private static decimal CalculateTodaySpend(
        IReportDataProvider provider,
        DateOnly today,
        FiatCurrency targetCurrency,
        IReadOnlySet<string>? excludedCategoryIds)
    {
        if (!provider.TransactionsByDate.TryGetValue(today, out var todayTxs) || todayTxs.Count == 0)
            return 0m;

        var total = 0m;
        foreach (var tx in todayTxs)
        {
            var isExcluded = tx.IsExcluded ||
                             (excludedCategoryIds is not null &&
                              tx.CategoryId is not null &&
                              excludedCategoryIds.Contains(tx.CategoryId.ToString()));
            if (isExcluded)
                continue;

            if (!provider.Accounts.TryGetValue(tx.FromAccountId, out var account))
                continue;

            if (tx.Type == TransactionEntityType.Bitcoin && tx.FromSatAmount < 0)
            {
                var btcAmount = Math.Abs(tx.FromSatAmount.Value) / HistoricalRateConverter.SatoshisPerBitcoin;
                total += HistoricalRateConverter.ConvertToFiat(btcAmount, "BTC", targetCurrency.Code, today, provider);
            }
            else if (tx.Type == TransactionEntityType.Fiat && tx.FromFiatAmount < 0 && !string.IsNullOrEmpty(account.Currency))
            {
                total += HistoricalRateConverter.ConvertToFiat(Math.Abs(tx.FromFiatAmount.Value), account.Currency, targetCurrency.Code, today, provider);
            }
        }

        return Math.Round(total, 2);
    }

    private static IReadOnlySet<string>? GetExcludedCategoryIds(GetBurnRateQuery query, IReportDataProvider provider)
    {
        if (query.CategoryIds.Length == 0)
            return null;

        var selectedIds = query.CategoryIds.ToHashSet();
        var excluded = provider.Categories.Keys
            .Select(id => id.ToString())
            .Where(id => !selectedIds.Contains(id))
            .ToHashSet();

        return excluded.Count > 0 ? excluded : null;
    }
}
