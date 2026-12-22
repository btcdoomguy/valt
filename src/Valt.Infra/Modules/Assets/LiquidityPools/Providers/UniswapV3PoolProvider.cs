using System.Numerics;
using Microsoft.Extensions.Logging;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Math;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Providers;

internal abstract class V3StylePoolProviderBase : ILiquidityPoolProvider
{
    private const string ZeroAddress = "0x0000000000000000000000000000000000000000";

    private readonly IEvmJsonRpcClient _rpcClient;
    private readonly ILogger _logger;

    public abstract LiquidityPoolProtocol Protocol { get; }

    protected virtual bool QueryPoolFeeSeparately => false;

    protected V3StylePoolProviderBase(IEvmJsonRpcClient rpcClient, ILogger logger)
    {
        _rpcClient = rpcClient;
        _logger = logger;
    }

    protected virtual (string CallData, int PositionWordValue) BuildGetPoolCall(
        string token0,
        string token1,
        byte[] positionsData)
    {
        var fee = AbiDecoder.DecodeUint24(positionsData, 4);
        var callData = AbiEncoder.EncodeCall(
            "getPool(address,address,uint24)",
            AbiEncoder.EncodeAddress(token0),
            AbiEncoder.EncodeAddress(token1),
            AbiEncoder.EncodeUint24((uint)fee));
        return (callData, fee);
    }

    public async Task<RawLiquidityPoolPosition?> FetchRawPositionAsync(
        LiquidityPoolNetwork network,
        string positionTokenId,
        string? customRpcUrl = null,
        CancellationToken ct = default)
    {
        if (!BigInteger.TryParse(positionTokenId, out var tokenId) || tokenId < 0)
            return null;

        var contracts = ChainRegistry.GetV3Contracts(Protocol, network);

        // 1. NFPM.positions(uint256 tokenId)
        // Returns 12 words: nonce(0), operator(1), token0(2), token1(3), fee|tickSpacing(4), tickLower(5), tickUpper(6),
        // liquidity(7), feeGrowthInside0LastX128(8), feeGrowthInside1LastX128(9), tokensOwed0(10), tokensOwed1(11)
        var posCall = AbiEncoder.EncodeCall("positions(uint256)", AbiEncoder.EncodeUint256(tokenId));
        var posData = await _rpcClient.EthCallAsync(network, contracts.NonfungiblePositionManager, posCall, customRpcUrl, ct);
        if (posData.Length < 12 * 32)
        {
            _logger.LogWarning("[{Protocol}] Invalid positions() response for token {TokenId} on {Network}",
                Protocol, positionTokenId, network);
            return null;
        }

        var token0 = AbiDecoder.DecodeAddress(posData, 2);
        var token1 = AbiDecoder.DecodeAddress(posData, 3);
        var (poolCall, positionWord4Value) = BuildGetPoolCall(token0, token1, posData);
        var tickLower = AbiDecoder.DecodeInt24(posData, 5);
        var tickUpper = AbiDecoder.DecodeInt24(posData, 6);
        var liquidity = AbiDecoder.DecodeUint128(posData, 7);
        var feeGrowthInside0Last = AbiDecoder.DecodeUint256(posData, 8);
        var feeGrowthInside1Last = AbiDecoder.DecodeUint256(posData, 9);
        var tokensOwed0 = AbiDecoder.DecodeUint128(posData, 10);
        var tokensOwed1 = AbiDecoder.DecodeUint128(posData, 11);

        // 2. Factory.getPool(address token0, address token1, uint24 fee | int24 tickSpacing)
        var poolAddrData = await _rpcClient.EthCallAsync(network, contracts.Factory, poolCall, customRpcUrl, ct);
        if (poolAddrData.Length < 32)
            return null;

        var poolAddress = AbiDecoder.DecodeAddress(poolAddrData, 0);
        if (string.Equals(poolAddress, ZeroAddress, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("[{Protocol}] Pool not found for token {TokenId} ({Token0}/{Token1} param={Param}) on {Network}",
                Protocol, positionTokenId, token0, token1, positionWord4Value, network);
            return null;
        }

        // 3. Pool.slot0(), feeGrowthGlobal0X128(), feeGrowthGlobal1X128(), ticks(tickLower), ticks(tickUpper) (+ fee() for Slipstream)
        var slot0Task = _rpcClient.EthCallAsync(network, poolAddress, AbiEncoder.EncodeCall("slot0()"), customRpcUrl, ct);
        var fg0Task = _rpcClient.EthCallAsync(network, poolAddress, AbiEncoder.EncodeCall("feeGrowthGlobal0X128()"), customRpcUrl, ct);
        var fg1Task = _rpcClient.EthCallAsync(network, poolAddress, AbiEncoder.EncodeCall("feeGrowthGlobal1X128()"), customRpcUrl, ct);
        var tickLowerTask = _rpcClient.EthCallAsync(network, poolAddress, AbiEncoder.EncodeCall("ticks(int24)", AbiEncoder.EncodeInt24(tickLower)), customRpcUrl, ct);
        var tickUpperTask = _rpcClient.EthCallAsync(network, poolAddress, AbiEncoder.EncodeCall("ticks(int24)", AbiEncoder.EncodeInt24(tickUpper)), customRpcUrl, ct);
        Task<byte[]>? feeTask = QueryPoolFeeSeparately
            ? _rpcClient.EthCallAsync(network, poolAddress, AbiEncoder.EncodeCall("fee()"), customRpcUrl, ct)
            : null;

        if (feeTask is not null)
            await Task.WhenAll(slot0Task, fg0Task, fg1Task, tickLowerTask, tickUpperTask, feeTask);
        else
            await Task.WhenAll(slot0Task, fg0Task, fg1Task, tickLowerTask, tickUpperTask);

        var slot0Data = slot0Task.Result;
        var sqrtPriceX96 = AbiDecoder.DecodeUint256(slot0Data, 0);
        var currentTick = AbiDecoder.DecodeInt24(slot0Data, 1);

        var feeGrowthGlobal0 = AbiDecoder.DecodeUint256(fg0Task.Result, 0);
        var feeGrowthGlobal1 = AbiDecoder.DecodeUint256(fg1Task.Result, 0);

        // ticks(int24) returns: liquidityGross(0), liquidityNet(1), feeGrowthOutside0X128(2), feeGrowthOutside1X128(3), ...
        var tickLowerData = tickLowerTask.Result;
        var tickUpperData = tickUpperTask.Result;
        var fgOutside0Lower = AbiDecoder.DecodeUint256(tickLowerData, 2);
        var fgOutside1Lower = AbiDecoder.DecodeUint256(tickLowerData, 3);
        var fgOutside0Upper = AbiDecoder.DecodeUint256(tickUpperData, 2);
        var fgOutside1Upper = AbiDecoder.DecodeUint256(tickUpperData, 3);

        var feeGrowthInside0 = ConcentratedLiquidityMath.ComputeFeeGrowthInside(
            tickLower, tickUpper, currentTick, feeGrowthGlobal0, fgOutside0Lower, fgOutside0Upper);
        var feeGrowthInside1 = ConcentratedLiquidityMath.ComputeFeeGrowthInside(
            tickLower, tickUpper, currentTick, feeGrowthGlobal1, fgOutside1Lower, fgOutside1Upper);

        var uncollected0 = ConcentratedLiquidityMath.ComputeUncollectedFees(liquidity, feeGrowthInside0, feeGrowthInside0Last, tokensOwed0);
        var uncollected1 = ConcentratedLiquidityMath.ComputeUncollectedFees(liquidity, feeGrowthInside1, feeGrowthInside1Last, tokensOwed1);

        var feeTierBps = feeTask is not null
            ? (feeTask.Result.Length >= 32 ? AbiDecoder.DecodeUint24(feeTask.Result, 0) : 0)
            : positionWord4Value;

        return new RawLiquidityPoolPosition(
            Token0Address: token0,
            Token1Address: token1,
            FeeTierBps: feeTierBps,
            TickLower: tickLower,
            TickUpper: tickUpper,
            CurrentTick: currentTick,
            SqrtPriceX96: sqrtPriceX96,
            Liquidity: liquidity,
            UncollectedFees0Raw: uncollected0,
            UncollectedFees1Raw: uncollected1);
    }
}

internal sealed class UniswapV3PoolProvider : V3StylePoolProviderBase
{
    public override LiquidityPoolProtocol Protocol => LiquidityPoolProtocol.UniswapV3;

    public UniswapV3PoolProvider(IEvmJsonRpcClient rpcClient, ILogger<UniswapV3PoolProvider> logger)
        : base(rpcClient, logger) { }
}

internal sealed class PancakeSwapV3PoolProvider : V3StylePoolProviderBase
{
    public override LiquidityPoolProtocol Protocol => LiquidityPoolProtocol.PancakeSwapV3;

    public PancakeSwapV3PoolProvider(IEvmJsonRpcClient rpcClient, ILogger<PancakeSwapV3PoolProvider> logger)
        : base(rpcClient, logger) { }
}

internal sealed class SushiSwapV3PoolProvider : V3StylePoolProviderBase
{
    public override LiquidityPoolProtocol Protocol => LiquidityPoolProtocol.SushiSwapV3;

    public SushiSwapV3PoolProvider(IEvmJsonRpcClient rpcClient, ILogger<SushiSwapV3PoolProvider> logger)
        : base(rpcClient, logger) { }
}

internal sealed class HyperSwapV3PoolProvider : V3StylePoolProviderBase
{
    public override LiquidityPoolProtocol Protocol => LiquidityPoolProtocol.HyperSwapV3;

    public HyperSwapV3PoolProvider(IEvmJsonRpcClient rpcClient, ILogger<HyperSwapV3PoolProvider> logger)
        : base(rpcClient, logger) { }
}
