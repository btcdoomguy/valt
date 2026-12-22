namespace Valt.Core.Modules.Assets;

public enum LiquidityPoolProtocol
{
    UniswapV3 = 0,
    UniswapV4 = 1,
    PancakeSwapV3 = 2,
    SushiSwapV3 = 3,
    AerodromeSlipstream = 4,
    VelodromeSlipstream = 5,
    HyperSwapV3 = 6
}

public enum LiquidityPoolNetwork
{
    Base = 0,
    Ethereum = 1,
    Arbitrum = 2,
    Polygon = 3,
    Optimism = 4,
    HyperEvm = 5
}

public enum LiquidityPoolRangeStatus
{
    InRange = 0,
    BelowRange = 1,
    AboveRange = 2,
    Closed = 3
}
