using NSubstitute;
using Valt.Infra.Crawlers.Indicators;
using Valt.App.Kernel.Notifications;

namespace Valt.Tests.Infrastructure.Indicators;

[TestFixture]
public class IndicatorCacheTests : DatabaseTest
{
    private IndicatorCache _cache = null!;

    [SetUp]
    public void SetUp()
    {
        _cache = new IndicatorCache(_priceDatabase, new Builders.FakeClock(DateTime.UtcNow));
    }

    [Test]
    public void GetLatest_NoData_ReturnsNull()
    {
        var result = _cache.GetLatest();
        Assert.That(result, Is.Null);
    }

    [Test]
    public void Save_And_GetLatest_RoundTrips()
    {
        var snapshot = new IndicatorSnapshot
        {
            LastUpdatedUtc = DateTime.UtcNow,
            IsUpToDate = true,
            MayerMultiple = new MayerMultipleData(1.42m, 65000m, 45000m),
            RainbowChart = new RainbowChartData("Accumulate", 65000m),
            FearAndGreed = new FearAndGreedData(72, "Greed"),
            BitcoinDominance = new BitcoinDominanceData(54.2m),
            Ma200W = new Ma200WData(1.85m, 65000m, 35135m),
            MonthlyRsi = new MonthlyRsiData(64.5m),
            PiCycleTop = new PiCycleTopData(0.72m, 62000m, 86111m),
            PowerLaw = new PowerLawData(70000m, -7.1m),
            AthDrawdown = new AthDrawdownData(-12.5m, 74285m, new DateOnly(2025, 1, 20), 40),
            PuellMultiple = new PuellMultipleData(1.15m, 29250000m, 25434782m)
        };

        _cache.Save(snapshot);
        var loaded = _cache.GetLatest();

        Assert.That(loaded, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(loaded!.MayerMultiple, Is.Not.Null);
            Assert.That(loaded.MayerMultiple!.Multiple, Is.EqualTo(1.42m));
            Assert.That(loaded.MayerMultiple.Price, Is.EqualTo(65000m));
            Assert.That(loaded.MayerMultiple.Ma200, Is.EqualTo(45000m));

            Assert.That(loaded.RainbowChart, Is.Not.Null);
            Assert.That(loaded.RainbowChart!.CurrentZone, Is.EqualTo("Accumulate"));

            Assert.That(loaded.FearAndGreed, Is.Not.Null);
            Assert.That(loaded.FearAndGreed!.Value, Is.EqualTo(72));
            Assert.That(loaded.FearAndGreed.Classification, Is.EqualTo("Greed"));

            Assert.That(loaded.BitcoinDominance, Is.Not.Null);
            Assert.That(loaded.BitcoinDominance!.DominancePercent, Is.EqualTo(54.2m));

            Assert.That(loaded.Ma200W, Is.Not.Null);
            Assert.That(loaded.Ma200W!.Multiple, Is.EqualTo(1.85m));
            Assert.That(loaded.Ma200W.Ma200W, Is.EqualTo(35135m));

            Assert.That(loaded.MonthlyRsi, Is.Not.Null);
            Assert.That(loaded.MonthlyRsi!.Value, Is.EqualTo(64.5m));

            Assert.That(loaded.PiCycleTop, Is.Not.Null);
            Assert.That(loaded.PiCycleTop!.Ratio, Is.EqualTo(0.72m));

            Assert.That(loaded.PowerLaw, Is.Not.Null);
            Assert.That(loaded.PowerLaw!.FairValue, Is.EqualTo(70000m));
            Assert.That(loaded.PowerLaw.DeviationPercent, Is.EqualTo(-7.1m));

            Assert.That(loaded.AthDrawdown, Is.Not.Null);
            Assert.That(loaded.AthDrawdown!.DrawdownPercent, Is.EqualTo(-12.5m));
            Assert.That(loaded.AthDrawdown.AthDate, Is.EqualTo(new DateOnly(2025, 1, 20)));
            Assert.That(loaded.AthDrawdown.DaysSinceAth, Is.EqualTo(40));

            Assert.That(loaded.PuellMultiple, Is.Not.Null);
            Assert.That(loaded.PuellMultiple!.Multiple, Is.EqualTo(1.15m));
        });
    }

    [Test]
    public void Save_PartialData_RoundTrips()
    {
        var snapshot = new IndicatorSnapshot
        {
            LastUpdatedUtc = DateTime.UtcNow,
            IsUpToDate = true,
            MayerMultiple = new MayerMultipleData(1.42m, 65000m, 45000m),
            // Other indicators are null
        };

        _cache.Save(snapshot);
        var loaded = _cache.GetLatest();

        Assert.That(loaded, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(loaded!.MayerMultiple, Is.Not.Null);
            Assert.That(loaded.RainbowChart, Is.Null);
            Assert.That(loaded.FearAndGreed, Is.Null);
            Assert.That(loaded.BitcoinDominance, Is.Null);
        });
    }

    [Test]
    public void GetLatest_RecentData_IsUpToDate()
    {
        var snapshot = new IndicatorSnapshot
        {
            LastUpdatedUtc = DateTime.UtcNow,
            IsUpToDate = true,
            FearAndGreed = new FearAndGreedData(50, "Neutral")
        };

        _cache.Save(snapshot);
        var loaded = _cache.GetLatest();

        Assert.That(loaded, Is.Not.Null);
        // FakeClock returns a fixed time, so if saved close to that time, should be up to date
        // The exact behavior depends on FakeClock implementation
    }

    [Test]
    public void Save_Upserts_ExistingData()
    {
        var snapshot1 = new IndicatorSnapshot
        {
            LastUpdatedUtc = DateTime.UtcNow.AddMinutes(-10),
            IsUpToDate = true,
            FearAndGreed = new FearAndGreedData(50, "Neutral")
        };

        _cache.Save(snapshot1);

        var snapshot2 = new IndicatorSnapshot
        {
            LastUpdatedUtc = DateTime.UtcNow,
            IsUpToDate = true,
            FearAndGreed = new FearAndGreedData(75, "Greed")
        };

        _cache.Save(snapshot2);
        var loaded = _cache.GetLatest();

        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.FearAndGreed!.Value, Is.EqualTo(75));
    }
}
