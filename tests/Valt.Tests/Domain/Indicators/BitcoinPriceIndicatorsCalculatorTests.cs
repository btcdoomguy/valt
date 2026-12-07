using Valt.Core.Modules.Indicators;

namespace Valt.Tests.Domain.Indicators;

[TestFixture]
public class BitcoinPriceIndicatorsCalculatorTests
{
    [Test]
    public void Calculate_EmptySeries_ReturnsAllNulls()
    {
        var result = BitcoinPriceIndicatorsCalculator.Calculate([]);

        Assert.Multiple(() =>
        {
            Assert.That(result.MayerMultiple, Is.Null);
            Assert.That(result.Ma200W, Is.Null);
            Assert.That(result.MonthlyRsi, Is.Null);
            Assert.That(result.PiCycleTop, Is.Null);
            Assert.That(result.PowerLaw, Is.Null);
            Assert.That(result.AthDrawdown, Is.Null);
            Assert.That(result.PuellMultiple, Is.Null);
        });
    }

    [Test]
    public void Calculate_ShortSeries_ComputesPowerLawAndAthOnly()
    {
        var prices = GenerateDailyPrices(new DateOnly(2025, 1, 1), 30, _ => 100_000m);

        var result = BitcoinPriceIndicatorsCalculator.Calculate(prices);

        Assert.Multiple(() =>
        {
            Assert.That(result.MayerMultiple, Is.Null);
            Assert.That(result.Ma200W, Is.Null);
            Assert.That(result.MonthlyRsi, Is.Null);
            Assert.That(result.PiCycleTop, Is.Null);
            Assert.That(result.PuellMultiple, Is.Null);
            Assert.That(result.PowerLaw, Is.Not.Null);
            Assert.That(result.AthDrawdown, Is.Not.Null);
            Assert.That(result.AthDrawdown!.DrawdownPercent, Is.EqualTo(0m));
            Assert.That(result.AthDrawdown.DaysSinceAth, Is.EqualTo(0));
        });
    }

    [Test]
    public void Calculate_MayerMultiple_Matches200DaySma()
    {
        // 199 days at 50,000 + 1 day at 100,000 => SMA200 = (199*50000 + 100000)/200 = 50,250
        var prices = GenerateDailyPrices(new DateOnly(2025, 1, 1), 200, i => i == 199 ? 100_000m : 50_000m);

        var result = BitcoinPriceIndicatorsCalculator.Calculate(prices);

        Assert.That(result.MayerMultiple, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result.MayerMultiple!.Price, Is.EqualTo(100_000m));
            Assert.That(result.MayerMultiple.Ma200, Is.EqualTo(50_250m));
            Assert.That(result.MayerMultiple.Multiple, Is.EqualTo(1.99m));
        });
    }

    [Test]
    public void Calculate_Ma200W_Requires1400DaysAndComputesMultiple()
    {
        var tooShort = GenerateDailyPrices(new DateOnly(2021, 1, 1), 1399, _ => 40_000m);
        Assert.That(BitcoinPriceIndicatorsCalculator.Calculate(tooShort).Ma200W, Is.Null);

        // 1399 days at 40,000 + 1 day at 80,000 => MA200W = 40,028.57, multiple = 2.00
        var full = GenerateDailyPrices(new DateOnly(2021, 1, 1), 1400, i => i == 1399 ? 80_000m : 40_000m);
        var result = BitcoinPriceIndicatorsCalculator.Calculate(full);

        Assert.That(result.Ma200W, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result.Ma200W!.Price, Is.EqualTo(80_000m));
            Assert.That(result.Ma200W.Ma200W, Is.EqualTo(40_028.57m));
            Assert.That(result.Ma200W.Multiple, Is.EqualTo(2.00m));
        });
    }

    [Test]
    public void Calculate_PiCycleTop_Matches111DmaOver2x350Dma()
    {
        // Constant price: 111DMA = P, 2*350DMA = 2P => ratio = 0.50
        var constant = GenerateDailyPrices(new DateOnly(2024, 1, 1), 350, _ => 60_000m);
        var result = BitcoinPriceIndicatorsCalculator.Calculate(constant);

        Assert.That(result.PiCycleTop, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result.PiCycleTop!.Ma111, Is.EqualTo(60_000m));
            Assert.That(result.PiCycleTop.Ma350X2, Is.EqualTo(120_000m));
            Assert.That(result.PiCycleTop.Ratio, Is.EqualTo(0.50m));
        });
    }

    [Test]
    public void Calculate_MonthlyRsi_StrictlyIncreasingIs100_StrictlyDecreasingIs0_FlatIs50()
    {
        var up = GenerateMonthlyEndPrices(2024, 1, 16, m => 10_000m + m * 1_000m);
        var down = GenerateMonthlyEndPrices(2024, 1, 16, m => 50_000m - m * 1_000m);
        var flat = GenerateMonthlyEndPrices(2024, 1, 16, _ => 50_000m);

        Assert.Multiple(() =>
        {
            Assert.That(BitcoinPriceIndicatorsCalculator.Calculate(up).MonthlyRsi!.Value, Is.EqualTo(100.0m));
            Assert.That(BitcoinPriceIndicatorsCalculator.Calculate(down).MonthlyRsi!.Value, Is.EqualTo(0.0m));
            Assert.That(BitcoinPriceIndicatorsCalculator.Calculate(flat).MonthlyRsi!.Value, Is.EqualTo(50.0m));
        });
    }

    [Test]
    public void Calculate_MonthlyRsi_MixedSeries_MatchesWilderFormula()
    {
        // 15 monthly closes: alternating +2000 and -1000 over 14 deltas (7 gains of 2000, 7 losses of 1000)
        // avgGain = 14000/14 = 1000, avgLoss = 7000/14 = 500, RS = 2.0, RSI = 100 - 100/3 = 66.7
        var closes = new decimal[15];
        closes[0] = 30_000m;
        for (var i = 1; i < 15; i++)
            closes[i] = closes[i - 1] + (i % 2 == 1 ? 2_000m : -1_000m);

        var series = GenerateMonthlyEndPrices(2024, 1, 15, m => closes[m]);
        var result = BitcoinPriceIndicatorsCalculator.Calculate(series);

        Assert.That(result.MonthlyRsi, Is.Not.Null);
        Assert.That(result.MonthlyRsi!.Value, Is.EqualTo(66.7m));
    }

    [Test]
    public void Calculate_PowerLaw_ProducesExpectedFairValueAndDeviation()
    {
        // 2024-01-01 is 5476 days after genesis (2009-01-03) -> Santostasi fair value ~$68,500
        var series = new List<DailyBtcPrice> { new(new DateOnly(2024, 1, 1), 68_500m) };
        var result = BitcoinPriceIndicatorsCalculator.Calculate(series);

        Assert.That(result.PowerLaw, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result.PowerLaw!.FairValue, Is.InRange(65_000m, 72_000m));
            Assert.That(Math.Abs(result.PowerLaw.DeviationPercent), Is.LessThan(5m));
        });
    }

    [Test]
    public void Calculate_AthDrawdown_TracksPeakPriceDateAndDays()
    {
        var series = new List<DailyBtcPrice>
        {
            new(new DateOnly(2025, 1, 1), 80_000m),
            new(new DateOnly(2025, 1, 10), 100_000m),
            new(new DateOnly(2025, 1, 20), 75_000m)
        };

        var result = BitcoinPriceIndicatorsCalculator.Calculate(series);

        Assert.That(result.AthDrawdown, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result.AthDrawdown!.AthPrice, Is.EqualTo(100_000m));
            Assert.That(result.AthDrawdown.AthDate, Is.EqualTo(new DateOnly(2025, 1, 10)));
            Assert.That(result.AthDrawdown.DrawdownPercent, Is.EqualTo(-25.0m));
            Assert.That(result.AthDrawdown.DaysSinceAth, Is.EqualTo(10));
        });
    }

    [Test]
    public void Calculate_PuellMultiple_ConstantPriceWithinSingleHalvingEraIs1()
    {
        // All 365 days in 2025 (3.125 BTC/block era) at constant $80,000 => Puell = 1.00
        var series = GenerateDailyPrices(new DateOnly(2025, 1, 1), 365, _ => 80_000m);

        var result = BitcoinPriceIndicatorsCalculator.Calculate(series);

        Assert.That(result.PuellMultiple, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result.PuellMultiple!.Multiple, Is.EqualTo(1.00m));
            Assert.That(result.PuellMultiple.DailyIssuanceUsd, Is.EqualTo(144m * 3.125m * 80_000m));
            Assert.That(result.PuellMultiple.Ma365IssuanceUsd, Is.EqualTo(144m * 3.125m * 80_000m));
        });
    }

    [Test]
    public void Calculate_PuellMultiple_HalvingDropReducesMultipleBelowOne()
    {
        // Span across the 2024-04-20 halving at constant price: latest day emits 3.125 BTC while earlier days emitted 6.25 BTC
        var series = GenerateDailyPrices(new DateOnly(2023, 6, 1), 365, _ => 60_000m);
        var result = BitcoinPriceIndicatorsCalculator.Calculate(series);

        Assert.That(result.PuellMultiple, Is.Not.Null);
        Assert.That(result.PuellMultiple!.Multiple, Is.LessThan(0.6m));
    }

    [Test]
    public void GetBlockSubsidy_ReturnsExpectedRewardPerEra()
    {
        Assert.Multiple(() =>
        {
            Assert.That(BitcoinPriceIndicatorsCalculator.GetBlockSubsidy(new DateOnly(2010, 1, 1)), Is.EqualTo(50m));
            Assert.That(BitcoinPriceIndicatorsCalculator.GetBlockSubsidy(new DateOnly(2013, 1, 1)), Is.EqualTo(25m));
            Assert.That(BitcoinPriceIndicatorsCalculator.GetBlockSubsidy(new DateOnly(2017, 1, 1)), Is.EqualTo(12.5m));
            Assert.That(BitcoinPriceIndicatorsCalculator.GetBlockSubsidy(new DateOnly(2021, 1, 1)), Is.EqualTo(6.25m));
            Assert.That(BitcoinPriceIndicatorsCalculator.GetBlockSubsidy(new DateOnly(2025, 1, 1)), Is.EqualTo(3.125m));
            Assert.That(BitcoinPriceIndicatorsCalculator.GetBlockSubsidy(new DateOnly(2028, 5, 1)), Is.EqualTo(1.5625m));
        });
    }

    [Test]
    public void Calculate_LivePrice_AppendsTodayAndUpdatesIndicators()
    {
        var series = new List<DailyBtcPrice>
        {
            new(new DateOnly(2025, 1, 1), 100_000m),
            new(new DateOnly(2025, 1, 2), 90_000m)
        };

        var result = BitcoinPriceIndicatorsCalculator.Calculate(
            series,
            livePrice: 110_000m,
            liveDate: new DateOnly(2025, 1, 3));

        Assert.That(result.AthDrawdown, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result.AthDrawdown!.AthPrice, Is.EqualTo(110_000m));
            Assert.That(result.AthDrawdown.AthDate, Is.EqualTo(new DateOnly(2025, 1, 3)));
            Assert.That(result.AthDrawdown.DrawdownPercent, Is.EqualTo(0m));
            Assert.That(result.AthDrawdown.DaysSinceAth, Is.EqualTo(0));
        });
    }

    private static List<DailyBtcPrice> GenerateDailyPrices(DateOnly start, int count, Func<int, decimal> priceSelector)
    {
        var list = new List<DailyBtcPrice>(count);
        for (var i = 0; i < count; i++)
            list.Add(new DailyBtcPrice(start.AddDays(i), priceSelector(i)));
        return list;
    }

    private static List<DailyBtcPrice> GenerateMonthlyEndPrices(int startYear, int startMonth, int months, Func<int, decimal> priceSelector)
    {
        var list = new List<DailyBtcPrice>(months);
        var date = new DateOnly(startYear, startMonth, 28);
        for (var i = 0; i < months; i++)
        {
            list.Add(new DailyBtcPrice(date.AddMonths(i), priceSelector(i)));
        }
        return list;
    }
}
