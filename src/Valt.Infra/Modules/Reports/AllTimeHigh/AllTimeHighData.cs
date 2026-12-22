using Valt.Core.Common;

namespace Valt.Infra.Modules.Reports.AllTimeHigh;

public record AllTimeHighData(DateOnly Date, FiatCurrency Currency, FiatValue Value, decimal DeclineFromAth)
{
    public bool HasAccountsWithoutTransactions { get; init; }

    /// <summary>
    /// The date when the maximum drawdown from ATH occurred (lowest point after ATH)
    /// </summary>
    public DateOnly? MaxDrawdownDate { get; init; }

    /// <summary>
    /// The maximum drawdown percentage from ATH (e.g., -50 means dropped 50% from ATH)
    /// </summary>
    public decimal? MaxDrawdownPercent { get; init; }

    /// <summary>
    /// The number of whole days between the report end date (yesterday) and the all-time-high date.
    /// Zero when the ATH occurred on the report end date; positive otherwise.
    /// </summary>
    public int DaysUnderWater { get; init; }

    /// <summary>
    /// The lowest fiat value observed after the historical ATH, used for O(1) live drawdown comparisons.
    /// Null when no drawdown occurred after the ATH.
    /// </summary>
    public decimal? PostAthMinValue { get; init; }
}