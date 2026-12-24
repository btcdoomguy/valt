using NSubstitute;
using Valt.Core.Common;
using Valt.Infra.Modules.Reports;

namespace Valt.Tests.Reports;

[TestFixture]
public class LiveRateReportDataProviderTests
{
    private static readonly DateOnly Today = new(2025, 3, 15);
    private static readonly DateOnly Yesterday = new(2025, 3, 14);

    [Test]
    public void Should_Override_UsdBitcoinPrice_Only_For_Today_When_Positive()
    {
        var inner = Substitute.For<IReportDataProvider>();
        inner.GetUsdBitcoinPriceAt(Today).Returns(100_000m);
        inner.GetUsdBitcoinPriceAt(Yesterday).Returns(95_000m);

        var sut = new LiveRateReportDataProvider(inner, Today, 105_000m, null);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sut.GetUsdBitcoinPriceAt(Today), Is.EqualTo(105_000m));
            Assert.That(sut.GetUsdBitcoinPriceAt(Yesterday), Is.EqualTo(95_000m));
        }
    }

    [TestCase(0)]
    [TestCase(-100)]
    public void Should_Fallback_To_Inner_When_LiveBtcPrice_Is_NonPositive(decimal invalidRate)
    {
        var inner = Substitute.For<IReportDataProvider>();
        inner.GetUsdBitcoinPriceAt(Today).Returns(100_000m);

        var sut = new LiveRateReportDataProvider(inner, Today, invalidRate, null);

        Assert.That(sut.GetUsdBitcoinPriceAt(Today), Is.EqualTo(100_000m));
    }

    [Test]
    public void Should_Return_One_For_Usd_And_Override_Other_Fiat_Only_For_Today()
    {
        var inner = Substitute.For<IReportDataProvider>();
        inner.GetFiatRateAt(Today, FiatCurrency.Brl).Returns(5.5m);
        inner.GetFiatRateAt(Yesterday, FiatCurrency.Brl).Returns(5.4m);
        inner.GetFiatRateAt(Today, FiatCurrency.Eur).Returns(0.92m);

        var liveRates = new Dictionary<string, decimal>
        {
            [FiatCurrency.Brl.Code] = 5.8m,
            [FiatCurrency.Eur.Code] = 0m
        };
        var sut = new LiveRateReportDataProvider(inner, Today, null, liveRates);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sut.GetFiatRateAt(Today, FiatCurrency.Usd), Is.EqualTo(1m));
            Assert.That(sut.GetFiatRateAt(Yesterday, FiatCurrency.Usd), Is.EqualTo(1m));
            Assert.That(sut.GetFiatRateAt(Today, FiatCurrency.Brl), Is.EqualTo(5.8m));
            Assert.That(sut.GetFiatRateAt(Yesterday, FiatCurrency.Brl), Is.EqualTo(5.4m));
            Assert.That(sut.GetFiatRateAt(Today, FiatCurrency.Eur), Is.EqualTo(0.92m));
        }
    }
}
