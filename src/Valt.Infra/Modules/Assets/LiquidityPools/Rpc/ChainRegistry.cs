using Valt.Core.Modules.Assets;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

internal sealed record UniswapV3Contracts(string NonfungiblePositionManager, string Factory);

internal sealed record UniswapV4Contracts(string PositionManager, string StateView);

internal static class ChainRegistry
{
    private static readonly IReadOnlyDictionary<LiquidityPoolNetwork, IReadOnlyList<string>> DefaultRpcUrls =
        new Dictionary<LiquidityPoolNetwork, IReadOnlyList<string>>
        {
            [LiquidityPoolNetwork.Base] =
            [
                "https://mainnet.base.org",
                "https://base.llamarpc.com",
                "https://base-rpc.publicnode.com"
            ],
            [LiquidityPoolNetwork.Ethereum] =
            [
                "https://eth.llamarpc.com",
                "https://ethereum-rpc.publicnode.com"
            ],
            [LiquidityPoolNetwork.Arbitrum] =
            [
                "https://arb1.arbitrum.io/rpc",
                "https://arbitrum-one-rpc.publicnode.com"
            ],
            [LiquidityPoolNetwork.Polygon] =
            [
                "https://polygon-rpc.com",
                "https://polygon-bor-rpc.publicnode.com"
            ],
            [LiquidityPoolNetwork.Optimism] =
            [
                "https://mainnet.optimism.io",
                "https://optimism-rpc.publicnode.com"
            ]
        };

    private static readonly IReadOnlyDictionary<LiquidityPoolNetwork, UniswapV3Contracts> V3Contracts =
        new Dictionary<LiquidityPoolNetwork, UniswapV3Contracts>
        {
            [LiquidityPoolNetwork.Base] = new(
                "0x03a520b32C04BF3bEEf7BEb72E919cf822Ed34f1",
                "0x33128a8fC17869897dcE68Ed026d694621f6FDfD"),
            [LiquidityPoolNetwork.Ethereum] = new(
                "0xC36442b4a4522E871399CD717aBDD847Ab11FE88",
                "0x1F98431c8aD98523631AE4a59f267346ea31F984"),
            [LiquidityPoolNetwork.Arbitrum] = new(
                "0xC36442b4a4522E871399CD717aBDD847Ab11FE88",
                "0x1F98431c8aD98523631AE4a59f267346ea31F984"),
            [LiquidityPoolNetwork.Polygon] = new(
                "0xC36442b4a4522E871399CD717aBDD847Ab11FE88",
                "0x1F98431c8aD98523631AE4a59f267346ea31F984"),
            [LiquidityPoolNetwork.Optimism] = new(
                "0xC36442b4a4522E871399CD717aBDD847Ab11FE88",
                "0x1F98431c8aD98523631AE4a59f267346ea31F984")
        };

    private static readonly IReadOnlyDictionary<LiquidityPoolNetwork, UniswapV4Contracts> V4Contracts =
        new Dictionary<LiquidityPoolNetwork, UniswapV4Contracts>
        {
            [LiquidityPoolNetwork.Base] = new(
                "0x7c5f5a4bbd8fd63184577525326123b519429bdc",
                "0xa3c0c9b65bad0b08107aa264b0f3db444b867a71"),
            [LiquidityPoolNetwork.Ethereum] = new(
                "0xbd216513d74c8cf14cf4747e6aaa6420ff64ee9e",
                "0x7ffe42c4a5deea5b0fec41c94c136cf115597227"),
            [LiquidityPoolNetwork.Arbitrum] = new(
                "0xd88f38f930b7952f2db2432cb002e7abbf3dd869",
                "0x76fd297e2d437cd7f76d50f01afe6160f86e9990")
        };

    public static IReadOnlyList<string> GetDefaultRpcUrls(LiquidityPoolNetwork network) =>
        DefaultRpcUrls.TryGetValue(network, out var urls)
            ? urls
            : throw new NotSupportedException($"Unsupported network: {network}");

    public static UniswapV3Contracts GetUniswapV3Contracts(LiquidityPoolNetwork network) =>
        V3Contracts.TryGetValue(network, out var contracts)
            ? contracts
            : throw new NotSupportedException($"Uniswap V3 is not configured for {network}");

    public static UniswapV4Contracts GetUniswapV4Contracts(LiquidityPoolNetwork network) =>
        V4Contracts.TryGetValue(network, out var contracts)
            ? contracts
            : throw new NotSupportedException($"Uniswap V4 is not configured for {network}");

    public static bool IsSupported(LiquidityPoolProtocol protocol, LiquidityPoolNetwork network) => protocol switch
    {
        LiquidityPoolProtocol.UniswapV3 => V3Contracts.ContainsKey(network),
        LiquidityPoolProtocol.UniswapV4 => V4Contracts.ContainsKey(network),
        _ => false
    };

    public static IReadOnlyList<LiquidityPoolNetwork> GetSupportedNetworks(LiquidityPoolProtocol protocol) => protocol switch
    {
        LiquidityPoolProtocol.UniswapV3 => V3Contracts.Keys.ToList(),
        LiquidityPoolProtocol.UniswapV4 => V4Contracts.Keys.ToList(),
        _ => []
    };

    public static string GetDefiLlamaChainSlug(LiquidityPoolNetwork network) => network switch
    {
        LiquidityPoolNetwork.Base => "base",
        LiquidityPoolNetwork.Ethereum => "ethereum",
        LiquidityPoolNetwork.Arbitrum => "arbitrum",
        LiquidityPoolNetwork.Polygon => "polygon",
        LiquidityPoolNetwork.Optimism => "optimism",
        _ => throw new NotSupportedException($"Unsupported network: {network}")
    };
}
