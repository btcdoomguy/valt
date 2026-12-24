using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Valt.Infra.Crawlers.Indicators;
using Valt.UI.Lang;
using Valt.UI.UserControls;

namespace Valt.UI.Views.Main.Tabs.Reports.Panels;

/// <summary>
/// Panel displaying market indicators (Mayer Multiple, Rainbow Chart, Fear & Greed, BTC Dominance).
/// </summary>
public partial class IndicatorsPanelViewModel : DashboardPanelViewModel
{
    private readonly IIndicatorCache _indicatorCache;

    public IndicatorsPanelViewModel(IIndicatorCache indicatorCache, ILogger<IndicatorsPanelViewModel> logger)
        : base(logger)
    {
        _indicatorCache = indicatorCache;
    }

    public override Task RefreshAsync()
    {
        var cached = _indicatorCache.GetLatest();
        if (cached is not null)
        {
            Dispatcher.UIThread.Post(() => UpdateIndicatorsData(cached));
        }
        else
        {
            IsLoading = false;
        }
        return Task.CompletedTask;
    }

    public void UpdateIndicatorsData(IndicatorSnapshot snapshot)
    {
        var rows = new ObservableCollection<RowItem>();

        if (snapshot.MayerMultiple is not null)
            rows.Add(new RowItem(language.Reports_Indicators_MayerMultiple,
                snapshot.MayerMultiple.Multiple.ToString("F2"),
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun("> 2.4", Bold: true), new TooltipRun(": overvalued")]),
                    new TooltipLine([new TooltipRun("1.0", Bold: true), new TooltipRun(": fair value")]),
                    new TooltipLine([new TooltipRun("< 0.8", Bold: true), new TooltipRun(": buying opportunity")]),
                ]),
                Url: "https://charts.bitcoin.com/mayer.html",
                RightTextForeground: DashboardDataBrushes.ForMayerMultiple(snapshot.MayerMultiple.Multiple)));

        if (snapshot.RainbowChart is not null)
            rows.Add(new RowItem(language.Reports_Indicators_RainbowChart,
                snapshot.RainbowChart.CurrentZone,
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun("Zones (low\u2192high):", Bold: true)]),
                    new TooltipLine([new TooltipRun("Fire Sale \u2192 Basically a Fire Sale \u2192 Buy! \u2192 Accumulate \u2192 Still Cheap \u2192 HODL! \u2192 Is this a bubble? \u2192 FOMO Intensifies \u2192 Sell. Seriously, SELL! \u2192 Maximum Bubble Territory")]),
                ]),
                Url: "https://charts.bitcoin.com/rainbow.html"));

        if (snapshot.FearAndGreed is not null)
            rows.Add(new RowItem(language.Reports_Indicators_FearAndGreed,
                $"{snapshot.FearAndGreed.Value} - {snapshot.FearAndGreed.Classification}",
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun("0\u201325", Bold: true), new TooltipRun(": Extreme Fear (buy)")]),
                    new TooltipLine([new TooltipRun("26\u201350", Bold: true), new TooltipRun(": Fear")]),
                    new TooltipLine([new TooltipRun("51\u201375", Bold: true), new TooltipRun(": Greed")]),
                    new TooltipLine([new TooltipRun("76\u2013100", Bold: true), new TooltipRun(": Extreme Greed (sell)")]),
                ]),
                Url: "https://alternative.me/crypto/fear-and-greed-index/",
                RightTextForeground: DashboardDataBrushes.ForFearAndGreed(snapshot.FearAndGreed.Value)));

        if (snapshot.BitcoinDominance is not null)
            rows.Add(new RowItem(language.Reports_Indicators_BtcDominance,
                $"{snapshot.BitcoinDominance.DominancePercent:F1}%",
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun("> 60%", Bold: true), new TooltipRun(": Bitcoin season")]),
                    new TooltipLine([new TooltipRun("< 40%", Bold: true), new TooltipRun(": Altcoin season")]),
                ]),
                Url: "https://www.coingecko.com/en/global-charts"));

        if (snapshot.Ma200W is not null)
            rows.Add(new RowItem(language.Reports_Indicators_Ma200W,
                $"{snapshot.Ma200W.Multiple:F2}x",
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun($"200W MA: ${snapshot.Ma200W.Ma200W:N0}", Bold: true)]),
                    new TooltipLine([new TooltipRun("\u2264 1.1x", Bold: true), new TooltipRun(": accumulation zone")]),
                    new TooltipLine([new TooltipRun("1.1\u20132.5x", Bold: true), new TooltipRun(": mid-cycle")]),
                    new TooltipLine([new TooltipRun("> 2.5x", Bold: true), new TooltipRun(": overextended")]),
                ]),
                RightTextForeground: DashboardDataBrushes.ForMa200WMultiple(snapshot.Ma200W.Multiple)));

        if (snapshot.MonthlyRsi is not null)
            rows.Add(new RowItem(language.Reports_Indicators_MonthlyRsi,
                snapshot.MonthlyRsi.Value.ToString("F1"),
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun("14-month Wilder RSI", Bold: true)]),
                    new TooltipLine([new TooltipRun("\u2264 45", Bold: true), new TooltipRun(": oversold (buy)")]),
                    new TooltipLine([new TooltipRun("45\u201375", Bold: true), new TooltipRun(": neutral / trend")]),
                    new TooltipLine([new TooltipRun("\u2265 75", Bold: true), new TooltipRun(": overbought (top zone)")]),
                ]),
                RightTextForeground: DashboardDataBrushes.ForMonthlyRsi(snapshot.MonthlyRsi.Value)));

        if (snapshot.PiCycleTop is not null)
            rows.Add(new RowItem(language.Reports_Indicators_PiCycleTop,
                snapshot.PiCycleTop.Ratio.ToString("F2"),
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun($"111DMA: ${snapshot.PiCycleTop.Ma111:N0} / 2\u00D7350DMA: ${snapshot.PiCycleTop.Ma350X2:N0}", Bold: true)]),
                    new TooltipLine([new TooltipRun("< 0.70", Bold: true), new TooltipRun(": far from cycle top")]),
                    new TooltipLine([new TooltipRun("0.70\u20130.90", Bold: true), new TooltipRun(": warming up")]),
                    new TooltipLine([new TooltipRun("\u2265 1.00", Bold: true), new TooltipRun(": cycle top signal")]),
                ]),
                RightTextForeground: DashboardDataBrushes.ForPiCycleRatio(snapshot.PiCycleTop.Ratio)));

        if (snapshot.PowerLaw is not null)
            rows.Add(new RowItem(language.Reports_Indicators_PowerLaw,
                $"{snapshot.PowerLaw.DeviationPercent:+0.0;-0.0;0.0}%",
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun($"Fair value: ${snapshot.PowerLaw.FairValue:N0}", Bold: true)]),
                    new TooltipLine([new TooltipRun("\u2264 -20%", Bold: true), new TooltipRun(": undervalued")]),
                    new TooltipLine([new TooltipRun("-20% to +50%", Bold: true), new TooltipRun(": fair corridor")]),
                    new TooltipLine([new TooltipRun("> +50%", Bold: true), new TooltipRun(": overheated")]),
                ]),
                RightTextForeground: DashboardDataBrushes.ForPowerLawDeviation(snapshot.PowerLaw.DeviationPercent)));

        if (snapshot.AthDrawdown is not null)
            rows.Add(new RowItem(language.Reports_Indicators_AthDrawdown,
                $"{snapshot.AthDrawdown.DrawdownPercent:0.0}% ({snapshot.AthDrawdown.DaysSinceAth}d)",
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun($"ATH: ${snapshot.AthDrawdown.AthPrice:N0} ({snapshot.AthDrawdown.AthDate:yyyy-MM-dd})", Bold: true)]),
                    new TooltipLine([new TooltipRun("\u2264 -50%", Bold: true), new TooltipRun(": deep drawdown")]),
                    new TooltipLine([new TooltipRun("-20% to -50%", Bold: true), new TooltipRun(": correction")]),
                    new TooltipLine([new TooltipRun("> -20%", Bold: true), new TooltipRun(": near ATH")]),
                ]),
                RightTextForeground: DashboardDataBrushes.ForBtcAthDrawdown(snapshot.AthDrawdown.DrawdownPercent)));

        if (snapshot.PuellMultiple is not null)
            rows.Add(new RowItem(language.Reports_Indicators_PuellMultiple,
                snapshot.PuellMultiple.Multiple.ToString("F2"),
                Tooltip: new TooltipContent([
                    new TooltipLine([new TooltipRun("Daily issuance vs 365d MA (est.)", Bold: true)]),
                    new TooltipLine([new TooltipRun("\u2264 0.5", Bold: true), new TooltipRun(": undervalued (buy)")]),
                    new TooltipLine([new TooltipRun("0.5\u20132.5", Bold: true), new TooltipRun(": normal")]),
                    new TooltipLine([new TooltipRun("> 2.5", Bold: true), new TooltipRun(": overheated (sell)")]),
                ]),
                RightTextForeground: DashboardDataBrushes.ForPuellMultiple(snapshot.PuellMultiple.Multiple)));

        var isStale = !snapshot.IsUpToDate;
        SetData(language.Reports_Indicators_Title, rows, "\uE6C4", isStale, footerNote: language.Reports_Disclaimer_LastClosedDay);
    }
}
