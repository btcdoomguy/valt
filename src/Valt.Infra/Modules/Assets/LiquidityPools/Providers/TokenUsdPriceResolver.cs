using System.Text.Json;
using Microsoft.Extensions.Logging;
using Valt.Core.Modules.Assets;
using Valt.Infra.Crawlers.LivePriceCrawlers.Bitcoin.Providers;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Providers;

internal sealed class TokenUsdPriceResolver
{
    private static readonly HashSet<string> UsdStablecoins = new(StringComparer.OrdinalIgnoreCase)
    {
        "USDC", "USDT", "DAI", "USDbC", "USDe", "FDUSD", "FRAX", "LUSD", "PYUSD", "USDC.e", "USDT.e",
        "USD₮0", "USDT0", "feUSD", "USDH"
    };

    private static readonly HashSet<string> BtcPeggedTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "cbBTC", "WBTC", "tBTC", "BTCB", "BTC.b", "LBTC", "solvBTC", "UBTC"
    };

    private readonly IBitcoinPriceProvider _bitcoinPriceProvider;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TokenUsdPriceResolver> _logger;

    public TokenUsdPriceResolver(
        IBitcoinPriceProvider bitcoinPriceProvider,
        IHttpClientFactory httpClientFactory,
        ILogger<TokenUsdPriceResolver> logger)
    {
        _bitcoinPriceProvider = bitcoinPriceProvider;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public static bool IsUsdStablecoin(string symbol) => UsdStablecoins.Contains(symbol.Trim());

    public static bool IsBtcPegged(string symbol) => BtcPeggedTokens.Contains(symbol.Trim());

    /// <summary>
    /// Resolves (Token0PriceUsd, Token1PriceUsd) using:
    /// 1) Stablecoin pair -> $1.00 + pool price ratio (zero extra HTTP calls for cbBTC/USDC)
    /// 2) BTC-pegged pair -> Valt live BTC price + pool price ratio
    /// 3) DefiLlama free keyless coins API fallback
    /// </summary>
    public async Task<(decimal Token0PriceUsd, decimal Token1PriceUsd)> ResolvePricesAsync(
        LiquidityPoolNetwork network,
        string token0Symbol,
        string token0Address,
        string token1Symbol,
        string token1Address,
        decimal poolPriceToken1PerToken0,
        CancellationToken ct = default)
    {
        // Tier 1: USD stablecoin on either side
        if (IsUsdStablecoin(token1Symbol))
            return (poolPriceToken1PerToken0, 1m);

        if (IsUsdStablecoin(token0Symbol))
        {
            var token1Usd = poolPriceToken1PerToken0 > 0 ? 1m / poolPriceToken1PerToken0 : 0m;
            return (1m, token1Usd);
        }

        // Tier 2: BTC-pegged token on either side (uses Valt's live BTC price)
        if (IsBtcPegged(token0Symbol) || IsBtcPegged(token1Symbol))
        {
            var btcUsd = await GetLiveBtcPriceUsdAsync(ct);
            if (btcUsd > 0)
            {
                if (IsBtcPegged(token0Symbol))
                {
                    var token1Usd = poolPriceToken1PerToken0 > 0 ? btcUsd / poolPriceToken1PerToken0 : 0m;
                    return (btcUsd, token1Usd);
                }
                else
                {
                    var token0Usd = btcUsd * poolPriceToken1PerToken0;
                    return (token0Usd, btcUsd);
                }
            }
        }

        // Tier 3: DefiLlama free keyless endpoint
        return await FetchFromDefiLlamaAsync(network, token0Address, token1Address, poolPriceToken1PerToken0, ct);
    }

    private async Task<decimal> GetLiveBtcPriceUsdAsync(CancellationToken ct)
    {
        try
        {
            var btcPrice = await _bitcoinPriceProvider.GetAsync();
            var usd = btcPrice.Items.FirstOrDefault(x =>
                string.Equals(x.CurrencyCode, "USD", StringComparison.OrdinalIgnoreCase));
            return usd?.Price ?? 0m;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[TokenUsdPriceResolver] Failed to get live BTC USD price");
            return 0m;
        }
    }

    private async Task<(decimal Token0PriceUsd, decimal Token1PriceUsd)> FetchFromDefiLlamaAsync(
        LiquidityPoolNetwork network,
        string token0Address,
        string token1Address,
        decimal poolPriceToken1PerToken0,
        CancellationToken ct)
    {
        try
        {
            var chain = ChainRegistry.GetDefiLlamaChainSlug(network);
            var key0 = BuildLlamaKey(chain, token0Address);
            var key1 = BuildLlamaKey(chain, token1Address);
            var url = $"https://coins.llama.fi/prices/current/{key0},{key1}";

            var client = _httpClientFactory.CreateClient(HttpClientNames.LiquidityPoolRpc);
            using var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                return (0m, 0m);

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("coins", out var coins))
                return (0m, 0m);

            var price0 = TryReadLlamaPrice(coins, key0);
            var price1 = TryReadLlamaPrice(coins, key1);

            if (price0 > 0 && price1 == 0 && poolPriceToken1PerToken0 > 0)
                price1 = price0 / poolPriceToken1PerToken0;
            else if (price1 > 0 && price0 == 0 && poolPriceToken1PerToken0 > 0)
                price0 = price1 * poolPriceToken1PerToken0;

            return (price0, price1);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[TokenUsdPriceResolver] DefiLlama fallback failed for {Network}", network);
            return (0m, 0m);
        }
    }

    private static string BuildLlamaKey(string chain, string address)
    {
        var normalized = address.Trim().ToLowerInvariant();
        if (normalized == "0x0000000000000000000000000000000000000000")
            return "coingecko:ethereum";
        return $"{chain}:{normalized}";
    }

    private static decimal TryReadLlamaPrice(JsonElement coins, string key)
    {
        if (coins.TryGetProperty(key, out var coinEl) &&
            coinEl.TryGetProperty("price", out var priceEl) &&
            priceEl.TryGetDecimal(out var price))
        {
            return price;
        }
        return 0m;
    }
}
