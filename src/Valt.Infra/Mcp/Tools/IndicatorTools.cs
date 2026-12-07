using System.ComponentModel;
using ModelContextProtocol.Server;
using Valt.Infra.Crawlers.Indicators;

namespace Valt.Infra.Mcp.Tools;

[McpServerToolType]
public class IndicatorTools
{
    [McpServerTool, Description("Get current Bitcoin macro and cycle indicators including Mayer Multiple, Rainbow Chart, Fear & Greed Index, Bitcoin Dominance, 200-Week MA Multiple, Monthly RSI (14M), Pi Cycle Top Ratio, Power Law Fair Value, BTC ATH Drawdown, and Puell Multiple. Returns cached data if available.")]
    public static IndicatorResultDto GetBitcoinIndicators(IIndicatorCache indicatorCache)
    {
        var snapshot = indicatorCache.GetLatest();
        if (snapshot is null)
        {
            return new IndicatorResultDto
            {
                Available = false,
                Message = "No indicator data available yet. Data will be fetched by the background job within 2 minutes."
            };
        }

        return new IndicatorResultDto
        {
            Available = true,
            IsUpToDate = snapshot.IsUpToDate,
            LastUpdatedUtc = snapshot.LastUpdatedUtc.ToString("O"),
            MayerMultiple = snapshot.MayerMultiple is not null
                ? new MayerMultipleDto
                {
                    Multiple = snapshot.MayerMultiple.Multiple,
                    Price = snapshot.MayerMultiple.Price,
                    Ma200 = snapshot.MayerMultiple.Ma200
                }
                : null,
            RainbowChart = snapshot.RainbowChart is not null
                ? new RainbowChartDto
                {
                    CurrentZone = snapshot.RainbowChart.CurrentZone,
                    Price = snapshot.RainbowChart.Price
                }
                : null,
            FearAndGreed = snapshot.FearAndGreed is not null
                ? new FearAndGreedDto
                {
                    Value = snapshot.FearAndGreed.Value,
                    Classification = snapshot.FearAndGreed.Classification
                }
                : null,
            BitcoinDominance = snapshot.BitcoinDominance is not null
                ? new BitcoinDominanceDto
                {
                    DominancePercent = snapshot.BitcoinDominance.DominancePercent
                }
                : null,
            Ma200W = snapshot.Ma200W is not null
                ? new Ma200WDto
                {
                    Multiple = snapshot.Ma200W.Multiple,
                    Price = snapshot.Ma200W.Price,
                    Ma200W = snapshot.Ma200W.Ma200W
                }
                : null,
            MonthlyRsi = snapshot.MonthlyRsi is not null
                ? new MonthlyRsiDto
                {
                    Value = snapshot.MonthlyRsi.Value
                }
                : null,
            PiCycleTop = snapshot.PiCycleTop is not null
                ? new PiCycleTopDto
                {
                    Ratio = snapshot.PiCycleTop.Ratio,
                    Ma111 = snapshot.PiCycleTop.Ma111,
                    Ma350X2 = snapshot.PiCycleTop.Ma350X2
                }
                : null,
            PowerLaw = snapshot.PowerLaw is not null
                ? new PowerLawDto
                {
                    FairValue = snapshot.PowerLaw.FairValue,
                    DeviationPercent = snapshot.PowerLaw.DeviationPercent
                }
                : null,
            AthDrawdown = snapshot.AthDrawdown is not null
                ? new AthDrawdownDto
                {
                    DrawdownPercent = snapshot.AthDrawdown.DrawdownPercent,
                    AthPrice = snapshot.AthDrawdown.AthPrice,
                    AthDate = snapshot.AthDrawdown.AthDate.ToString("yyyy-MM-dd"),
                    DaysSinceAth = snapshot.AthDrawdown.DaysSinceAth
                }
                : null,
            PuellMultiple = snapshot.PuellMultiple is not null
                ? new PuellMultipleDto
                {
                    Multiple = snapshot.PuellMultiple.Multiple,
                    DailyIssuanceUsd = snapshot.PuellMultiple.DailyIssuanceUsd,
                    Ma365IssuanceUsd = snapshot.PuellMultiple.Ma365IssuanceUsd
                }
                : null
        };
    }

    #region DTOs

    public class IndicatorResultDto
    {
        public required bool Available { get; init; }
        public string? Message { get; init; }
        public bool IsUpToDate { get; init; }
        public string? LastUpdatedUtc { get; init; }
        public MayerMultipleDto? MayerMultiple { get; init; }
        public RainbowChartDto? RainbowChart { get; init; }
        public FearAndGreedDto? FearAndGreed { get; init; }
        public BitcoinDominanceDto? BitcoinDominance { get; init; }
        public Ma200WDto? Ma200W { get; init; }
        public MonthlyRsiDto? MonthlyRsi { get; init; }
        public PiCycleTopDto? PiCycleTop { get; init; }
        public PowerLawDto? PowerLaw { get; init; }
        public AthDrawdownDto? AthDrawdown { get; init; }
        public PuellMultipleDto? PuellMultiple { get; init; }
    }

    public class MayerMultipleDto
    {
        public required decimal Multiple { get; init; }
        public required decimal Price { get; init; }
        public required decimal Ma200 { get; init; }
    }

    public class RainbowChartDto
    {
        public required string CurrentZone { get; init; }
        public required decimal Price { get; init; }
    }

    public class FearAndGreedDto
    {
        public required int Value { get; init; }
        public required string Classification { get; init; }
    }

    public class BitcoinDominanceDto
    {
        public required decimal DominancePercent { get; init; }
    }

    public class Ma200WDto
    {
        public required decimal Multiple { get; init; }
        public required decimal Price { get; init; }
        public required decimal Ma200W { get; init; }
    }

    public class MonthlyRsiDto
    {
        public required decimal Value { get; init; }
    }

    public class PiCycleTopDto
    {
        public required decimal Ratio { get; init; }
        public required decimal Ma111 { get; init; }
        public required decimal Ma350X2 { get; init; }
    }

    public class PowerLawDto
    {
        public required decimal FairValue { get; init; }
        public required decimal DeviationPercent { get; init; }
    }

    public class AthDrawdownDto
    {
        public required decimal DrawdownPercent { get; init; }
        public required decimal AthPrice { get; init; }
        public required string AthDate { get; init; }
        public required int DaysSinceAth { get; init; }
    }

    public class PuellMultipleDto
    {
        public required decimal Multiple { get; init; }
        public required decimal DailyIssuanceUsd { get; init; }
        public required decimal Ma365IssuanceUsd { get; init; }
    }

    #endregion
}
