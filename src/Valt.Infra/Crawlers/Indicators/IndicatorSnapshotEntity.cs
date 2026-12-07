namespace Valt.Infra.Crawlers.Indicators;

public class IndicatorSnapshotEntity
{
    public string Id { get; set; } = "latest";
    public DateTime LastUpdatedUtc { get; set; }

    // Mayer Multiple
    public decimal? MayerMultiple_Multiple { get; set; }
    public decimal? MayerMultiple_Price { get; set; }
    public decimal? MayerMultiple_Ma200 { get; set; }

    // Rainbow Chart
    public string? RainbowChart_Zone { get; set; }
    public decimal? RainbowChart_Price { get; set; }

    // Fear & Greed
    public int? FearAndGreed_Value { get; set; }
    public string? FearAndGreed_Classification { get; set; }

    // Bitcoin Dominance
    public decimal? BitcoinDominance_Percent { get; set; }

    // 200-Week MA
    public decimal? Ma200W_Multiple { get; set; }
    public decimal? Ma200W_Price { get; set; }
    public decimal? Ma200W_Value { get; set; }

    // Monthly RSI (14M)
    public decimal? MonthlyRsi_Value { get; set; }

    // Pi Cycle Top
    public decimal? PiCycleTop_Ratio { get; set; }
    public decimal? PiCycleTop_Ma111 { get; set; }
    public decimal? PiCycleTop_Ma350X2 { get; set; }

    // Power Law Fair Value
    public decimal? PowerLaw_FairValue { get; set; }
    public decimal? PowerLaw_DeviationPercent { get; set; }

    // BTC ATH Drawdown
    public decimal? AthDrawdown_Percent { get; set; }
    public decimal? AthDrawdown_AthPrice { get; set; }
    public DateOnly? AthDrawdown_AthDate { get; set; }
    public int? AthDrawdown_DaysSinceAth { get; set; }

    // Puell Multiple (deterministic)
    public decimal? PuellMultiple_Multiple { get; set; }
    public decimal? PuellMultiple_DailyIssuanceUsd { get; set; }
    public decimal? PuellMultiple_Ma365IssuanceUsd { get; set; }

    public IndicatorSnapshot ToSnapshot(bool isUpToDate)
    {
        return new IndicatorSnapshot
        {
            LastUpdatedUtc = LastUpdatedUtc,
            IsUpToDate = isUpToDate,
            MayerMultiple = MayerMultiple_Multiple.HasValue
                ? new MayerMultipleData(MayerMultiple_Multiple.Value, MayerMultiple_Price ?? 0, MayerMultiple_Ma200 ?? 0)
                : null,
            RainbowChart = RainbowChart_Zone is not null
                ? new RainbowChartData(RainbowChart_Zone, RainbowChart_Price ?? 0)
                : null,
            FearAndGreed = FearAndGreed_Value.HasValue
                ? new FearAndGreedData(FearAndGreed_Value.Value, FearAndGreed_Classification ?? "Unknown")
                : null,
            BitcoinDominance = BitcoinDominance_Percent.HasValue
                ? new BitcoinDominanceData(BitcoinDominance_Percent.Value)
                : null,
            Ma200W = Ma200W_Multiple.HasValue
                ? new Ma200WData(Ma200W_Multiple.Value, Ma200W_Price ?? 0, Ma200W_Value ?? 0)
                : null,
            MonthlyRsi = MonthlyRsi_Value.HasValue
                ? new MonthlyRsiData(MonthlyRsi_Value.Value)
                : null,
            PiCycleTop = PiCycleTop_Ratio.HasValue
                ? new PiCycleTopData(PiCycleTop_Ratio.Value, PiCycleTop_Ma111 ?? 0, PiCycleTop_Ma350X2 ?? 0)
                : null,
            PowerLaw = PowerLaw_FairValue.HasValue && PowerLaw_DeviationPercent.HasValue
                ? new PowerLawData(PowerLaw_FairValue.Value, PowerLaw_DeviationPercent.Value)
                : null,
            AthDrawdown = AthDrawdown_Percent.HasValue && AthDrawdown_AthPrice.HasValue && AthDrawdown_AthDate.HasValue
                ? new AthDrawdownData(AthDrawdown_Percent.Value, AthDrawdown_AthPrice.Value, AthDrawdown_AthDate.Value, AthDrawdown_DaysSinceAth ?? 0)
                : null,
            PuellMultiple = PuellMultiple_Multiple.HasValue
                ? new PuellMultipleData(PuellMultiple_Multiple.Value, PuellMultiple_DailyIssuanceUsd ?? 0, PuellMultiple_Ma365IssuanceUsd ?? 0)
                : null
        };
    }

    public static IndicatorSnapshotEntity FromSnapshot(IndicatorSnapshot snapshot)
    {
        return new IndicatorSnapshotEntity
        {
            Id = "latest",
            LastUpdatedUtc = snapshot.LastUpdatedUtc,
            MayerMultiple_Multiple = snapshot.MayerMultiple?.Multiple,
            MayerMultiple_Price = snapshot.MayerMultiple?.Price,
            MayerMultiple_Ma200 = snapshot.MayerMultiple?.Ma200,
            RainbowChart_Zone = snapshot.RainbowChart?.CurrentZone,
            RainbowChart_Price = snapshot.RainbowChart?.Price,
            FearAndGreed_Value = snapshot.FearAndGreed?.Value,
            FearAndGreed_Classification = snapshot.FearAndGreed?.Classification,
            BitcoinDominance_Percent = snapshot.BitcoinDominance?.DominancePercent,
            Ma200W_Multiple = snapshot.Ma200W?.Multiple,
            Ma200W_Price = snapshot.Ma200W?.Price,
            Ma200W_Value = snapshot.Ma200W?.Ma200W,
            MonthlyRsi_Value = snapshot.MonthlyRsi?.Value,
            PiCycleTop_Ratio = snapshot.PiCycleTop?.Ratio,
            PiCycleTop_Ma111 = snapshot.PiCycleTop?.Ma111,
            PiCycleTop_Ma350X2 = snapshot.PiCycleTop?.Ma350X2,
            PowerLaw_FairValue = snapshot.PowerLaw?.FairValue,
            PowerLaw_DeviationPercent = snapshot.PowerLaw?.DeviationPercent,
            AthDrawdown_Percent = snapshot.AthDrawdown?.DrawdownPercent,
            AthDrawdown_AthPrice = snapshot.AthDrawdown?.AthPrice,
            AthDrawdown_AthDate = snapshot.AthDrawdown?.AthDate,
            AthDrawdown_DaysSinceAth = snapshot.AthDrawdown?.DaysSinceAth,
            PuellMultiple_Multiple = snapshot.PuellMultiple?.Multiple,
            PuellMultiple_DailyIssuanceUsd = snapshot.PuellMultiple?.DailyIssuanceUsd,
            PuellMultiple_Ma365IssuanceUsd = snapshot.PuellMultiple?.Ma365IssuanceUsd
        };
    }
}
