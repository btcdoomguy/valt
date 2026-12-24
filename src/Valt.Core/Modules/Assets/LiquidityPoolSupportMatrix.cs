namespace Valt.Core.Modules.Assets;

public static class LiquidityPoolSupportMatrix
{
    private static readonly IReadOnlyDictionary<LiquidityPoolProtocol, IReadOnlySet<LiquidityPoolNetwork>> SupportedNetworks =
        new Dictionary<LiquidityPoolProtocol, IReadOnlySet<LiquidityPoolNetwork>>
        {
            [LiquidityPoolProtocol.UniswapV3] = new HashSet<LiquidityPoolNetwork>
            {
                LiquidityPoolNetwork.Base,
                LiquidityPoolNetwork.Ethereum,
                LiquidityPoolNetwork.Arbitrum,
                LiquidityPoolNetwork.Polygon,
                LiquidityPoolNetwork.Optimism
            },
            [LiquidityPoolProtocol.SushiSwapV3] = new HashSet<LiquidityPoolNetwork>
            {
                LiquidityPoolNetwork.Base,
                LiquidityPoolNetwork.Ethereum,
                LiquidityPoolNetwork.Arbitrum,
                LiquidityPoolNetwork.Polygon,
                LiquidityPoolNetwork.Optimism
            },
            [LiquidityPoolProtocol.UniswapV4] = new HashSet<LiquidityPoolNetwork>
            {
                LiquidityPoolNetwork.Base,
                LiquidityPoolNetwork.Ethereum,
                LiquidityPoolNetwork.Arbitrum
            },
            [LiquidityPoolProtocol.PancakeSwapV3] = new HashSet<LiquidityPoolNetwork>
            {
                LiquidityPoolNetwork.Base,
                LiquidityPoolNetwork.Ethereum,
                LiquidityPoolNetwork.Arbitrum
            },
            [LiquidityPoolProtocol.AerodromeSlipstream] = new HashSet<LiquidityPoolNetwork>
            {
                LiquidityPoolNetwork.Base
            },
            [LiquidityPoolProtocol.VelodromeSlipstream] = new HashSet<LiquidityPoolNetwork>
            {
                LiquidityPoolNetwork.Optimism
            },
            [LiquidityPoolProtocol.HyperSwapV3] = new HashSet<LiquidityPoolNetwork>
            {
                LiquidityPoolNetwork.HyperEvm
            }
        };

    public static bool IsSupported(LiquidityPoolProtocol protocol, LiquidityPoolNetwork network) =>
        SupportedNetworks.TryGetValue(protocol, out var networks) && networks.Contains(network);

    public static string? GetUnsupportedMessage(LiquidityPoolProtocol protocol, LiquidityPoolNetwork network)
    {
        if (IsSupported(protocol, network))
            return null;

        return protocol switch
        {
            LiquidityPoolProtocol.UniswapV3 => "Uniswap V3 is only supported on Base, Ethereum, Arbitrum, Polygon, and Optimism.",
            LiquidityPoolProtocol.SushiSwapV3 => "SushiSwap V3 is only supported on Base, Ethereum, Arbitrum, Polygon, and Optimism.",
            LiquidityPoolProtocol.UniswapV4 => "Uniswap V4 is only supported on Base, Ethereum, and Arbitrum.",
            LiquidityPoolProtocol.PancakeSwapV3 => "PancakeSwap V3 is only supported on Base, Ethereum, and Arbitrum.",
            LiquidityPoolProtocol.AerodromeSlipstream => "Aerodrome Slipstream is only supported on Base.",
            LiquidityPoolProtocol.VelodromeSlipstream => "Velodrome Slipstream is only supported on Optimism.",
            LiquidityPoolProtocol.HyperSwapV3 => "HyperSwap V3 is only supported on HyperEVM.",
            _ => $"{protocol} is not supported on {network}."
        };
    }
}
