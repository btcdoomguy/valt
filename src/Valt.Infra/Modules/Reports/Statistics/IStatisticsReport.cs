using Valt.Core.Common;

namespace Valt.Infra.Modules.Reports.Statistics;

public interface IStatisticsReport
{
    /// <summary>
    /// Gets statistics data including median expenses and wealth coverage
    /// </summary>
    /// <param name="currency">The fiat currency to use for calculations</param>
    /// <param name="currentWealthInFiat">The current total wealth in the specified fiat currency</param>
    /// <param name="provider">The report data provider</param>
    /// <param name="excludedCategoryIds">Optional set of category IDs to exclude from calculations</param>
    /// <returns>Statistics data</returns>
    Task<StatisticsData> GetAsync(
        FiatCurrency currency,
        decimal currentWealthInFiat,
        IReportDataProvider provider,
        IReadOnlySet<string>? excludedCategoryIds = null);

    /// <summary>
    /// Recomputes wealth coverage fields in O(1) from a cached statistics baseline and updated live wealth.
    /// </summary>
    /// <param name="baseline">The cached statistics baseline</param>
    /// <param name="currentWealthInFiat">The updated current total wealth in the baseline currency</param>
    /// <returns>Updated statistics data with recalculated wealth coverage</returns>
    StatisticsData WithCurrentWealth(StatisticsData baseline, decimal currentWealthInFiat);
}
