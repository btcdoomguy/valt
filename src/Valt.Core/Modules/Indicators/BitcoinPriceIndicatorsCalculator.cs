namespace Valt.Core.Modules.Indicators;

public readonly record struct DailyBtcPrice(DateOnly Date, decimal Price);

public sealed record BitcoinPriceIndicatorsResult
{
    public LocalMayerMultipleResult? MayerMultiple { get; init; }
    public Ma200WResult? Ma200W { get; init; }
    public MonthlyRsiResult? MonthlyRsi { get; init; }
    public PiCycleTopResult? PiCycleTop { get; init; }
    public PowerLawResult? PowerLaw { get; init; }
    public AthDrawdownResult? AthDrawdown { get; init; }
    public PuellMultipleResult? PuellMultiple { get; init; }
}

public sealed record LocalMayerMultipleResult(decimal Multiple, decimal Price, decimal Ma200);
public sealed record Ma200WResult(decimal Multiple, decimal Price, decimal Ma200W);
public sealed record MonthlyRsiResult(decimal Value);
public sealed record PiCycleTopResult(decimal Ratio, decimal Ma111, decimal Ma350X2);
public sealed record PowerLawResult(decimal FairValue, decimal DeviationPercent);
public sealed record AthDrawdownResult(decimal DrawdownPercent, decimal AthPrice, DateOnly AthDate, int DaysSinceAth);
public sealed record PuellMultipleResult(decimal Multiple, decimal DailyIssuanceUsd, decimal Ma365IssuanceUsd);

/// <summary>
/// Pure static calculator for Bitcoin macro/cycle indicators derived strictly from daily BTC/USD price history.
/// </summary>
public static class BitcoinPriceIndicatorsCalculator
{
    private const int MayerWindowDays = 200;
    private const int Ma200WWindowDays = 1400; // 200 weeks * 7 days
    private const int PiCycleShortDays = 111;
    private const int PiCycleLongDays = 350;
    private const int PuellWindowDays = 365;
    private const int RsiPeriodMonths = 14;
    private const decimal TargetBlocksPerDay = 144m;

    // Giovanni Santostasi Bitcoin Power Law parameters: log10(price) = a + b * log10(daysSinceGenesis)
    private static readonly DateOnly GenesisDate = new(2009, 1, 3);
    private const double PowerLawIntercept = -17.01593313;
    private const double PowerLawSlope = 5.84509376;

    // Historical Bitcoin halving dates (UTC)
    private static readonly DateOnly Halving1 = new(2012, 11, 28);
    private static readonly DateOnly Halving2 = new(2016, 7, 9);
    private static readonly DateOnly Halving3 = new(2020, 5, 11);
    private static readonly DateOnly Halving4 = new(2024, 4, 20);
    private static readonly DateOnly Halving5Estimated = new(2028, 4, 20);
    private const int DaysPerHalvingEra = 1461; // ~4 years

    public static BitcoinPriceIndicatorsResult Calculate(
        IReadOnlyList<DailyBtcPrice> dailyPrices,
        decimal? livePrice = null,
        DateOnly? liveDate = null)
    {
        var series = NormalizeSeries(dailyPrices, livePrice, liveDate);
        if (series.Count == 0)
            return new BitcoinPriceIndicatorsResult();

        var latest = series[^1];

        return new BitcoinPriceIndicatorsResult
        {
            MayerMultiple = CalculateMayerMultiple(series, latest.Price),
            Ma200W = CalculateMa200W(series, latest.Price),
            MonthlyRsi = CalculateMonthlyRsi(series),
            PiCycleTop = CalculatePiCycleTop(series),
            PowerLaw = CalculatePowerLaw(latest.Date, latest.Price),
            AthDrawdown = CalculateAthDrawdown(series, latest),
            PuellMultiple = CalculatePuellMultiple(series)
        };
    }

    public static decimal GetBlockSubsidy(DateOnly date)
    {
        if (date < Halving1) return 50m;
        if (date < Halving2) return 25m;
        if (date < Halving3) return 12.5m;
        if (date < Halving4) return 6.25m;
        if (date < Halving5Estimated) return 3.125m;

        var extraHalvings = 1 + (date.DayNumber - Halving5Estimated.DayNumber) / DaysPerHalvingEra;
        var subsidy = 3.125m;
        for (var i = 0; i < extraHalvings && subsidy > 0m; i++)
            subsidy /= 2m;
        return subsidy;
    }

    private static List<DailyBtcPrice> NormalizeSeries(
        IReadOnlyList<DailyBtcPrice> dailyPrices,
        decimal? livePrice,
        DateOnly? liveDate)
    {
        var byDate = new SortedDictionary<DateOnly, decimal>();
        for (var i = 0; i < dailyPrices.Count; i++)
        {
            var entry = dailyPrices[i];
            if (entry.Price > 0m)
                byDate[entry.Date] = entry.Price;
        }

        if (livePrice is > 0m)
        {
            var effectiveDate = liveDate
                ?? (byDate.Count > 0 ? byDate.Keys.Max() : DateOnly.FromDateTime(DateTime.UtcNow));
            byDate[effectiveDate] = livePrice.Value;
        }

        var result = new List<DailyBtcPrice>(byDate.Count);
        foreach (var kvp in byDate)
            result.Add(new DailyBtcPrice(kvp.Key, kvp.Value));
        return result;
    }

    private static LocalMayerMultipleResult? CalculateMayerMultiple(List<DailyBtcPrice> series, decimal currentPrice)
    {
        if (series.Count < MayerWindowDays)
            return null;

        var ma200 = SimpleMovingAverage(series, MayerWindowDays);
        if (ma200 <= 0m)
            return null;

        var multiple = currentPrice / ma200;
        return new LocalMayerMultipleResult(
            Math.Round(multiple, 2),
            Math.Round(currentPrice, 2),
            Math.Round(ma200, 2));
    }

    private static Ma200WResult? CalculateMa200W(List<DailyBtcPrice> series, decimal currentPrice)
    {
        if (series.Count < Ma200WWindowDays)
            return null;

        var ma200W = SimpleMovingAverage(series, Ma200WWindowDays);
        if (ma200W <= 0m)
            return null;

        var multiple = currentPrice / ma200W;
        return new Ma200WResult(
            Math.Round(multiple, 2),
            Math.Round(currentPrice, 2),
            Math.Round(ma200W, 2));
    }

    private static MonthlyRsiResult? CalculateMonthlyRsi(List<DailyBtcPrice> series)
    {
        // Extract monthly closes (last available price in each calendar year-month)
        var monthlyCloses = new List<decimal>();
        var lastKey = -1;
        for (var i = 0; i < series.Count; i++)
        {
            var item = series[i];
            var key = item.Date.Year * 12 + item.Date.Month;
            if (key == lastKey)
            {
                monthlyCloses[^1] = item.Price;
            }
            else
            {
                monthlyCloses.Add(item.Price);
                lastKey = key;
            }
        }

        if (monthlyCloses.Count < RsiPeriodMonths + 1)
            return null;

        // Wilder's RSI (14-month)
        decimal sumGain = 0m;
        decimal sumLoss = 0m;
        for (var i = 1; i <= RsiPeriodMonths; i++)
        {
            var delta = monthlyCloses[i] - monthlyCloses[i - 1];
            if (delta > 0m) sumGain += delta;
            else sumLoss += -delta;
        }

        var avgGain = sumGain / RsiPeriodMonths;
        var avgLoss = sumLoss / RsiPeriodMonths;

        for (var i = RsiPeriodMonths + 1; i < monthlyCloses.Count; i++)
        {
            var delta = monthlyCloses[i] - monthlyCloses[i - 1];
            var gain = delta > 0m ? delta : 0m;
            var loss = delta < 0m ? -delta : 0m;

            avgGain = (avgGain * (RsiPeriodMonths - 1) + gain) / RsiPeriodMonths;
            avgLoss = (avgLoss * (RsiPeriodMonths - 1) + loss) / RsiPeriodMonths;
        }

        decimal rsi;
        if (avgLoss == 0m)
        {
            rsi = avgGain == 0m ? 50m : 100m;
        }
        else
        {
            var rs = avgGain / avgLoss;
            rsi = 100m - (100m / (1m + rs));
        }

        return new MonthlyRsiResult(Math.Round(rsi, 1));
    }

    private static PiCycleTopResult? CalculatePiCycleTop(List<DailyBtcPrice> series)
    {
        if (series.Count < PiCycleLongDays)
            return null;

        var ma111 = SimpleMovingAverage(series, PiCycleShortDays);
        var ma350X2 = SimpleMovingAverage(series, PiCycleLongDays) * 2m;
        if (ma350X2 <= 0m)
            return null;

        var ratio = ma111 / ma350X2;
        return new PiCycleTopResult(
            Math.Round(ratio, 2),
            Math.Round(ma111, 2),
            Math.Round(ma350X2, 2));
    }

    private static PowerLawResult? CalculatePowerLaw(DateOnly latestDate, decimal currentPrice)
    {
        var daysSinceGenesis = latestDate.DayNumber - GenesisDate.DayNumber;
        if (daysSinceGenesis <= 0)
            return null;

        var logFairValue = PowerLawIntercept + PowerLawSlope * Math.Log10(daysSinceGenesis);
        var fairValueDouble = Math.Pow(10.0, logFairValue);
        if (double.IsNaN(fairValueDouble) || double.IsInfinity(fairValueDouble) || fairValueDouble <= 0.0)
            return null;

        var fairValue = (decimal)fairValueDouble;
        var deviationPercent = (currentPrice - fairValue) / fairValue * 100m;
        return new PowerLawResult(
            Math.Round(fairValue, 2),
            Math.Round(deviationPercent, 1));
    }

    private static AthDrawdownResult CalculateAthDrawdown(List<DailyBtcPrice> series, DailyBtcPrice latest)
    {
        var ath = series[0];
        for (var i = 1; i < series.Count; i++)
        {
            if (series[i].Price >= ath.Price)
                ath = series[i];
        }

        var drawdownPercent = ath.Price > 0m
            ? (latest.Price - ath.Price) / ath.Price * 100m
            : 0m;
        var daysSinceAth = Math.Max(0, latest.Date.DayNumber - ath.Date.DayNumber);

        return new AthDrawdownResult(
            Math.Round(drawdownPercent, 1),
            Math.Round(ath.Price, 2),
            ath.Date,
            daysSinceAth);
    }

    private static PuellMultipleResult? CalculatePuellMultiple(List<DailyBtcPrice> series)
    {
        if (series.Count < PuellWindowDays)
            return null;

        var startIndex = series.Count - PuellWindowDays;
        decimal sumIssuanceUsd = 0m;
        decimal latestIssuanceUsd = 0m;

        for (var i = startIndex; i < series.Count; i++)
        {
            var item = series[i];
            var issuanceUsd = TargetBlocksPerDay * GetBlockSubsidy(item.Date) * item.Price;
            sumIssuanceUsd += issuanceUsd;
            if (i == series.Count - 1)
                latestIssuanceUsd = issuanceUsd;
        }

        var ma365IssuanceUsd = sumIssuanceUsd / PuellWindowDays;
        if (ma365IssuanceUsd <= 0m)
            return null;

        var multiple = latestIssuanceUsd / ma365IssuanceUsd;
        return new PuellMultipleResult(
            Math.Round(multiple, 2),
            Math.Round(latestIssuanceUsd, 2),
            Math.Round(ma365IssuanceUsd, 2));
    }

    private static decimal SimpleMovingAverage(List<DailyBtcPrice> series, int window)
    {
        var startIndex = series.Count - window;
        decimal sum = 0m;
        for (var i = startIndex; i < series.Count; i++)
            sum += series[i].Price;
        return sum / window;
    }
}
