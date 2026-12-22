using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Valt.Core.Modules.Assets;
using Valt.Infra.Crawlers.LivePriceCrawlers.Bitcoin.Providers;
using Valt.Infra.Crawlers.LivePriceCrawlers.Messages;
using Valt.Infra.Modules.Assets.LiquidityPools.Providers;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class TokenUsdPriceResolverTests
{
    [Test]
    public async Task ResolvePricesAsync_StablecoinPair_UsesPoolRatioWithZeroExternalCalls()
    {
        var btcProvider = Substitute.For<IBitcoinPriceProvider>();
        var httpFactory = Substitute.For<IHttpClientFactory>();
        var resolver = new TokenUsdPriceResolver(btcProvider, httpFactory, NullLogger<TokenUsdPriceResolver>.Instance);

        var (p0, p1) = await resolver.ResolvePricesAsync(
            LiquidityPoolNetwork.Base,
            "cbBTC", "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf",
            "USDC", "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913",
            poolPriceToken1PerToken0: 85000m);

        Assert.That(p0, Is.EqualTo(85000m));
        Assert.That(p1, Is.EqualTo(1m));
        await btcProvider.DidNotReceive().GetAsync();
        httpFactory.DidNotReceive().CreateClient(Arg.Any<string>());
    }

    [Test]
    public async Task ResolvePricesAsync_Token0Stablecoin_InvertsCorrectly()
    {
        var btcProvider = Substitute.For<IBitcoinPriceProvider>();
        var httpFactory = Substitute.For<IHttpClientFactory>();
        var resolver = new TokenUsdPriceResolver(btcProvider, httpFactory, NullLogger<TokenUsdPriceResolver>.Instance);

        var (p0, p1) = await resolver.ResolvePricesAsync(
            LiquidityPoolNetwork.Base,
            "USDC", "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913",
            "cbBTC", "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf",
            poolPriceToken1PerToken0: 1m / 80000m);

        Assert.That(p0, Is.EqualTo(1m));
        Assert.That(p1, Is.EqualTo(80000m).Within(0.01m));
    }

    [Test]
    public async Task ResolvePricesAsync_BtcPeggedPair_UsesLiveBtcPriceProvider()
    {
        var btcProvider = Substitute.For<IBitcoinPriceProvider>();
        btcProvider.GetAsync().Returns(new BtcPrice(
            DateTime.UtcNow,
            true,
            [new BtcPrice.Item("USD", 90000m)]));
        var httpFactory = Substitute.For<IHttpClientFactory>();
        var resolver = new TokenUsdPriceResolver(btcProvider, httpFactory, NullLogger<TokenUsdPriceResolver>.Instance);

        // 1 cbBTC = 30 WETH -> WETH = $3,000
        var (p0, p1) = await resolver.ResolvePricesAsync(
            LiquidityPoolNetwork.Base,
            "cbBTC", "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf",
            "WETH", "0x4200000000000000000000000000000000000006",
            poolPriceToken1PerToken0: 30m);

        Assert.That(p0, Is.EqualTo(90000m));
        Assert.That(p1, Is.EqualTo(3000m));
    }

    [TestCase("USD₮0")]
    [TestCase("USDT0")]
    [TestCase("feUSD")]
    [TestCase("USDH")]
    public async Task ResolvePricesAsync_HyperEvmStablecoinPair_UsesPoolRatioWithZeroExternalCalls(string stableSymbol)
    {
        var btcProvider = Substitute.For<IBitcoinPriceProvider>();
        var httpFactory = Substitute.For<IHttpClientFactory>();
        var resolver = new TokenUsdPriceResolver(btcProvider, httpFactory, NullLogger<TokenUsdPriceResolver>.Instance);

        var (p0, p1) = await resolver.ResolvePricesAsync(
            LiquidityPoolNetwork.HyperEvm,
            "WHYPE", "0x5555555555555555555555555555555555555555",
            stableSymbol, "0xb8ce59fc3717ada4c02eadf9682a9e934f625ebb",
            poolPriceToken1PerToken0: 25m);

        Assert.That(p0, Is.EqualTo(25m));
        Assert.That(p1, Is.EqualTo(1m));
        await btcProvider.DidNotReceive().GetAsync();
        httpFactory.DidNotReceive().CreateClient(Arg.Any<string>());
    }

    [Test]
    public async Task ResolvePricesAsync_HyperEvmUbtcPair_UsesLiveBtcPriceProvider()
    {
        var btcProvider = Substitute.For<IBitcoinPriceProvider>();
        btcProvider.GetAsync().Returns(new BtcPrice(
            DateTime.UtcNow,
            true,
            [new BtcPrice.Item("USD", 96000m)]));
        var httpFactory = Substitute.For<IHttpClientFactory>();
        var resolver = new TokenUsdPriceResolver(btcProvider, httpFactory, NullLogger<TokenUsdPriceResolver>.Instance);

        // 1 UBTC = 3200 WHYPE -> WHYPE = $30
        var (p0, p1) = await resolver.ResolvePricesAsync(
            LiquidityPoolNetwork.HyperEvm,
            "UBTC", "0x9fdbda0a5e284c32744d2f17ee5c74b284993463",
            "WHYPE", "0x5555555555555555555555555555555555555555",
            poolPriceToken1PerToken0: 3200m);

        Assert.That(p0, Is.EqualTo(96000m));
        Assert.That(p1, Is.EqualTo(30m));
    }
}
