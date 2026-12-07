namespace Valt.Infra.Crawlers.Indicators;

public record IndicatorSnapshot
{
    public DateTime LastUpdatedUtc { get; init; }
    public bool IsUpToDate { get; init; }
    public MayerMultipleData? MayerMultiple { get; init; }
    public RainbowChartData? RainbowChart { get; init; }
    public FearAndGreedData? FearAndGreed { get; init; }
    public BitcoinDominanceData? BitcoinDominance { get; init; }
    public Ma200WData? Ma200W { get; init; }
    public MonthlyRsiData? MonthlyRsi { get; init; }
    public PiCycleTopData? PiCycleTop { get; init; }
    public PowerLawData? PowerLaw { get; init; }
    public AthDrawdownData? AthDrawdown { get; init; }
    public PuellMultipleData? PuellMultiple { get; init; }
}

public record MayerMultipleData(decimal Multiple, decimal Price, decimal Ma200);

public record RainbowChartData(string CurrentZone, decimal Price);

public record FearAndGreedData(int Value, string Classification);

public record BitcoinDominanceData(decimal DominancePercent);

public record Ma200WData(decimal Multiple, decimal Price, decimal Ma200W);

public record MonthlyRsiData(decimal Value);

public record PiCycleTopData(decimal Ratio, decimal Ma111, decimal Ma350X2);

public record PowerLawData(decimal FairValue, decimal DeviationPercent);

public record AthDrawdownData(decimal DrawdownPercent, decimal AthPrice, DateOnly AthDate, int DaysSinceAth);

public record PuellMultipleData(decimal Multiple, decimal DailyIssuanceUsd, decimal Ma365IssuanceUsd);
