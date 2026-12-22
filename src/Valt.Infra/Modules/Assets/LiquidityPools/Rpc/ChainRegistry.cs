using Valt.Core.Modules.Assets;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

internal sealed record V3ProtocolContracts(string NonfungiblePositionManager, string Factory);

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
            ],
            [LiquidityPoolNetwork.HyperEvm] =
            [
                "https://rpc.hyperliquid.xyz/evm",
                "https://hyperliquid.drpc.org",
                "https://public.1rpc.io/hyperliquid"
            ]
        };

    private static readonly IReadOnlyDictionary<LiquidityPoolProtocol, IReadOnlyDictionary<LiquidityPoolNetwork, V3ProtocolContracts>> V3ProtocolRegistry =
        new Dictionary<LiquidityPoolProtocol, IReadOnlyDictionary<LiquidityPoolNetwork, V3ProtocolContracts>>
        {
            [LiquidityPoolProtocol.UniswapV3] = new Dictionary<LiquidityPoolNetwork, V3ProtocolContracts>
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
            },
            [LiquidityPoolProtocol.PancakeSwapV3] = new Dictionary<LiquidityPoolNetwork, V3ProtocolContracts>
            {
                [LiquidityPoolNetwork.Ethereum] = new(
                    "0x46A15B0b27311cedF172AB29E4f4766fbE7F4364",
                    "0x0BFbCF9fa4f9C56B0F40a671Ad40E0805A091865"),
                [LiquidityPoolNetwork.Arbitrum] = new(
                    "0x427bF5b37357632377eCbEC9de3626C71A5396c1",
                    "0x0BFbCF9fa4f9C56B0F40a671Ad40E0805A091865"),
                [LiquidityPoolNetwork.Base] = new(
                    "0x46A15B0b27311cedF172AB29E4f4766fbE7F4364",
                    "0x0BFbCF9fa4f9C56B0F40a671Ad40E0805A091865")
            },
            [LiquidityPoolProtocol.SushiSwapV3] = new Dictionary<LiquidityPoolNetwork, V3ProtocolContracts>
            {
                [LiquidityPoolNetwork.Ethereum] = new(
                    "0x2214A42d8e2A1d20635c2cb0664422c528B6A432",
                    "0xbACEB8eC6b9355Dfc0269C18bac9d6E2Bdc29C4F"),
                [LiquidityPoolNetwork.Arbitrum] = new(
                    "0xF0cBce1942A68BEB3d1b73F0dd86C8DCc363eF49",
                    "0x1af415a1EbA07a4986a52B6f2e7dE7003D82231e"),
                [LiquidityPoolNetwork.Base] = new(
                    "0x80C7DD17B01855a6D2347444a0FCC36136a314de",
                    "0xc35DADB65012eC5796536bD9864eD8773aBc74C4"),
                [LiquidityPoolNetwork.Polygon] = new(
                    "0xb7402ee99F0A008e461098AC3A27F4957Df89a40",
                    "0x917933899c6a5F8E37F31E19f92CdBFF7e8FF0e2"),
                [LiquidityPoolNetwork.Optimism] = new(
                    "0x1af415a1EbA07a4986a52B6f2e7dE7003D82231e",
                    "0x9c6522117e2ed1fE5bdb72bb0eD5E3f2bdE7DBe0")
            },
            [LiquidityPoolProtocol.AerodromeSlipstream] = new Dictionary<LiquidityPoolNetwork, V3ProtocolContracts>
            {
                [LiquidityPoolNetwork.Base] = new(
                    "0x827922686190790b37229fd06084350E74485b72",
                    "0x5e7BB104d84c7CB9B682AaC2F3d509f5F406809A")
            },
            [LiquidityPoolProtocol.VelodromeSlipstream] = new Dictionary<LiquidityPoolNetwork, V3ProtocolContracts>
            {
                [LiquidityPoolNetwork.Optimism] = new(
                    "0x416b433906b1B72FA758e166e239c43d68dC6F29",
                    "0xCc0bDDB707055e04e497aB22a59c2aF4391cd12F")
            },
            [LiquidityPoolProtocol.HyperSwapV3] = new Dictionary<LiquidityPoolNetwork, V3ProtocolContracts>
            {
                [LiquidityPoolNetwork.HyperEvm] = new(
                    "0x6eDA206207c09e5428F281761DdC0D300851fBC8",
                    "0xB1c0fa0B789320044A6F623cFe5eBda9562602E3")
            }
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

    public static V3ProtocolContracts GetV3Contracts(LiquidityPoolProtocol protocol, LiquidityPoolNetwork network) =>
        V3ProtocolRegistry.TryGetValue(protocol, out var byNetwork) &&
        byNetwork.TryGetValue(network, out var contracts)
            ? contracts
            : throw new NotSupportedException($"{protocol} is not configured for {network}");

    public static V3ProtocolContracts GetUniswapV3Contracts(LiquidityPoolNetwork network) =>
        GetV3Contracts(LiquidityPoolProtocol.UniswapV3, network);

    public static UniswapV4Contracts GetUniswapV4Contracts(LiquidityPoolNetwork network) =>
        V4Contracts.TryGetValue(network, out var contracts)
            ? contracts
            : throw new NotSupportedException($"Uniswap V4 is not configured for {network}");

    public static bool IsSupported(LiquidityPoolProtocol protocol, LiquidityPoolNetwork network) =>
        protocol == LiquidityPoolProtocol.UniswapV4
            ? V4Contracts.ContainsKey(network)
            : V3ProtocolRegistry.TryGetValue(protocol, out var byNetwork) && byNetwork.ContainsKey(network);

    public static IReadOnlyList<LiquidityPoolNetwork> GetSupportedNetworks(LiquidityPoolProtocol protocol) =>
        protocol == LiquidityPoolProtocol.UniswapV4
            ? V4Contracts.Keys.ToList()
            : V3ProtocolRegistry.TryGetValue(protocol, out var byNetwork)
                ? byNetwork.Keys.ToList()
                : [];

    public static string GetDefiLlamaChainSlug(LiquidityPoolNetwork network) => network switch
    {
        LiquidityPoolNetwork.Base => "base",
        LiquidityPoolNetwork.Ethereum => "ethereum",
        LiquidityPoolNetwork.Arbitrum => "arbitrum",
        LiquidityPoolNetwork.Polygon => "polygon",
        LiquidityPoolNetwork.Optimism => "optimism",
        LiquidityPoolNetwork.HyperEvm => "hyperliquid-l1",
        _ => throw new NotSupportedException($"Unsupported network: {network}")
    };
}
