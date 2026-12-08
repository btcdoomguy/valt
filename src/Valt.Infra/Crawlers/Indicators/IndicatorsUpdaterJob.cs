using Microsoft.Extensions.Logging;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Core.Modules.Indicators;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel.BackgroundJobs;
using Valt.App.Kernel.Notifications;

namespace Valt.Infra.Crawlers.Indicators;

internal class IndicatorsUpdaterJob : IBackgroundJob
{
    private readonly IBitcoinComIndicatorsProvider _bitcoinComProvider;
    private readonly IFearAndGreedProvider _fearAndGreedProvider;
    private readonly IBitcoinDominanceProvider _dominanceProvider;
    private readonly IIndicatorCache _indicatorCache;
    private readonly IPriceDatabase _priceDatabase;
    private readonly IClock _clock;
    private readonly INotificationPublisher _notificationPublisher;
    private readonly ILogger<IndicatorsUpdaterJob> _logger;

    public string Name => "Indicators updater job";
    public BackgroundJobSystemNames SystemName => BackgroundJobSystemNames.IndicatorsUpdater;
    public BackgroundJobTypes JobType => BackgroundJobTypes.PriceDatabase;
    public TimeSpan Interval => TimeSpan.FromSeconds(120);

    public IndicatorsUpdaterJob(
        IBitcoinComIndicatorsProvider bitcoinComProvider,
        IFearAndGreedProvider fearAndGreedProvider,
        IBitcoinDominanceProvider dominanceProvider,
        IIndicatorCache indicatorCache,
        IPriceDatabase priceDatabase,
        IClock clock,
        INotificationPublisher notificationPublisher,
        ILogger<IndicatorsUpdaterJob> logger)
    {
        _bitcoinComProvider = bitcoinComProvider;
        _fearAndGreedProvider = fearAndGreedProvider;
        _dominanceProvider = dominanceProvider;
        _indicatorCache = indicatorCache;
        _priceDatabase = priceDatabase;
        _clock = clock;
        _notificationPublisher = notificationPublisher;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("[IndicatorsUpdaterJob] Started");

        // Load cached snapshot on startup so UI shows stale data immediately
        var cached = _indicatorCache.GetLatest();
        if (cached is not null)
        {
            _logger.LogInformation("[IndicatorsUpdaterJob] Publishing cached indicator data from {Date}", cached.LastUpdatedUtc);
            await _notificationPublisher.PublishAsync(new IndicatorsUpdatedMessage(cached));
        }
    }

    public async Task RunAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("[IndicatorsUpdaterJob] Starting indicator update cycle");

        if (!_priceDatabase.HasDatabaseOpen)
        {
            _logger.LogInformation("[IndicatorsUpdaterJob] Price database not open, skipping update");
            return;
        }

        // Get previously cached values as fallback for any failed providers
        var previousSnapshot = _indicatorCache.GetLatest();

        // Fetch all indicators in parallel - each wrapped in try/catch
        var mayerTask = SafeFetchAsync(() => _bitcoinComProvider.GetMayerMultipleAsync(), "Mayer Multiple");
        var rainbowTask = SafeFetchAsync(() => _bitcoinComProvider.GetRainbowChartAsync(), "Rainbow Chart");
        var fearGreedTask = SafeFetchAsync(() => _fearAndGreedProvider.GetAsync(), "Fear & Greed");
        var dominanceTask = SafeFetchAsync(() => _dominanceProvider.GetAsync(), "BTC Dominance");

        await Task.WhenAll(mayerTask, rainbowTask, fearGreedTask, dominanceTask);

        var fetchedMayer = await mayerTask;
        var fetchedRainbow = await rainbowTask;
        var fetchedFearGreed = await fearGreedTask;
        var fetchedDominance = await dominanceTask;

        // Compute local price-derived indicators from prices.db (using live price if available)
        var livePrice = fetchedMayer?.Price ?? fetchedRainbow?.Price;
        var local = ComputeLocalIndicators(livePrice);

        var localMayer = local?.MayerMultiple is { } lm
            ? new MayerMultipleData(lm.Multiple, lm.Price, lm.Ma200)
            : null;

        var snapshot = new IndicatorSnapshot
        {
            LastUpdatedUtc = _clock.GetCurrentDateTimeUtc(),
            IsUpToDate = true,
            MayerMultiple = fetchedMayer ?? localMayer ?? previousSnapshot?.MayerMultiple,
            RainbowChart = fetchedRainbow ?? previousSnapshot?.RainbowChart,
            FearAndGreed = fetchedFearGreed ?? previousSnapshot?.FearAndGreed,
            BitcoinDominance = fetchedDominance ?? previousSnapshot?.BitcoinDominance,
            Ma200W = local?.Ma200W is { } ma200W
                ? new Ma200WData(ma200W.Multiple, ma200W.Price, ma200W.Ma200W)
                : previousSnapshot?.Ma200W,
            MonthlyRsi = local?.MonthlyRsi is { } rsi
                ? new MonthlyRsiData(rsi.Value)
                : previousSnapshot?.MonthlyRsi,
            PiCycleTop = local?.PiCycleTop is { } pi
                ? new PiCycleTopData(pi.Ratio, pi.Ma111, pi.Ma350X2)
                : previousSnapshot?.PiCycleTop,
            PowerLaw = local?.PowerLaw is { } pl
                ? new PowerLawData(pl.FairValue, pl.DeviationPercent)
                : previousSnapshot?.PowerLaw,
            AthDrawdown = local?.AthDrawdown is { } ath
                ? new AthDrawdownData(ath.DrawdownPercent, ath.AthPrice, ath.AthDate, ath.DaysSinceAth)
                : previousSnapshot?.AthDrawdown,
            PuellMultiple = local?.PuellMultiple is { } puell
                ? new PuellMultipleData(puell.Multiple, puell.DailyIssuanceUsd, puell.Ma365IssuanceUsd)
                : previousSnapshot?.PuellMultiple
        };

        _indicatorCache.Save(snapshot);
        await _notificationPublisher.PublishAsync(new IndicatorsUpdatedMessage(snapshot));

        _logger.LogInformation("[IndicatorsUpdaterJob] Indicator update completed successfully");
    }

    private BitcoinPriceIndicatorsResult? ComputeLocalIndicators(decimal? livePrice)
    {
        try
        {
            var btcCollection = _priceDatabase.GetBitcoinData();
            if (btcCollection is null)
                return null;

            var prices = btcCollection.FindAll()
                .Select(x => new DailyBtcPrice(DateOnly.FromDateTime(x.Date.ToUniversalTime()), x.Price))
                .ToList();

            if (prices.Count == 0)
                return null;

            var todayUtc = DateOnly.FromDateTime(_clock.GetCurrentDateTimeUtc());
            return BitcoinPriceIndicatorsCalculator.Calculate(prices, livePrice, todayUtc);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[IndicatorsUpdaterJob] Failed to compute local price indicators");
            return null;
        }
    }

    private async Task<T?> SafeFetchAsync<T>(Func<Task<T>> fetcher, string indicatorName) where T : class
    {
        try
        {
            return await fetcher();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[IndicatorsUpdaterJob] Failed to fetch {Indicator}", indicatorName);
            return null;
        }
    }
}
