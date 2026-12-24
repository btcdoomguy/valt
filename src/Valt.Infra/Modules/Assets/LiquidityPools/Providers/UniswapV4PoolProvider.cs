using System.Numerics;
using Microsoft.Extensions.Logging;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Math;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Providers;

internal sealed class UniswapV4PoolProvider : ILiquidityPoolProvider
{
    private readonly IEvmJsonRpcClient _rpcClient;
    private readonly ILogger<UniswapV4PoolProvider> _logger;

    public LiquidityPoolProtocol Protocol => LiquidityPoolProtocol.UniswapV4;

    public UniswapV4PoolProvider(IEvmJsonRpcClient rpcClient, ILogger<UniswapV4PoolProvider> logger)
    {
        _rpcClient = rpcClient;
        _logger = logger;
    }

    public async Task<RawLiquidityPoolPosition?> FetchRawPositionAsync(
        LiquidityPoolNetwork network,
        string positionTokenId,
        string? customRpcUrl = null,
        CancellationToken ct = default)
    {
        if (!BigInteger.TryParse(positionTokenId, out var tokenId) || tokenId < 0)
            return null;

        var contracts = ChainRegistry.GetUniswapV4Contracts(network);

        // 1. PositionManager.getPoolAndPositionInfo(uint256 tokenId)
        // Returns 6 static words: currency0(0), currency1(1), fee(2), tickSpacing(3), hooks(4), info(5)
        var infoCall = AbiEncoder.EncodeCall("getPoolAndPositionInfo(uint256)", AbiEncoder.EncodeUint256(tokenId));
        var infoData = await _rpcClient.EthCallAsync(network, contracts.PositionManager, infoCall, customRpcUrl, ct);
        if (infoData.Length < 6 * 32)
        {
            _logger.LogWarning("[UniswapV4] Invalid getPoolAndPositionInfo() response for token {TokenId} on {Network}", positionTokenId, network);
            return null;
        }

        var currency0 = AbiDecoder.DecodeAddress(infoData, 0);
        var currency1 = AbiDecoder.DecodeAddress(infoData, 1);
        var fee = AbiDecoder.DecodeUint24(infoData, 2);
        var tickSpacing = AbiDecoder.DecodeInt24(infoData, 3);
        var hooks = AbiDecoder.DecodeAddress(infoData, 4);
        var packedInfo = AbiDecoder.DecodeUint256(infoData, 5);

        // Unpack PositionInfo (LSB): bits 0-7 hasSubscriber, bits 8-31 tickLower (int24), bits 32-55 tickUpper (int24)
        var tickLower = UnpackSignedInt24((int)((packedInfo >> 8) & 0xFFFFFF));
        var tickUpper = UnpackSignedInt24((int)((packedInfo >> 32) & 0xFFFFFF));

        // 2. PoolId = keccak256(abi.encode(currency0, currency1, fee, tickSpacing, hooks))
        var poolKeyEncoded = AbiEncoder.ConcatWords(
            AbiEncoder.EncodeAddress(currency0),
            AbiEncoder.EncodeAddress(currency1),
            AbiEncoder.EncodeUint24((uint)fee),
            AbiEncoder.EncodeInt24(tickSpacing),
            AbiEncoder.EncodeAddress(hooks));
        var poolId = Keccak256.ComputeHash(poolKeyEncoded);
        var poolIdWord = AbiEncoder.EncodeBytes32(poolId);

        // 3. StateView.getSlot0(poolId), getPositionInfo(poolId, owner, tickLower, tickUpper, salt), getFeeGrowthInside(poolId, tickLower, tickUpper)
        var saltWord = AbiEncoder.EncodeUint256(tokenId);

        var slot0Call = AbiEncoder.EncodeCall("getSlot0(bytes32)", poolIdWord);
        var posInfoCall = AbiEncoder.EncodeCall(
            "getPositionInfo(bytes32,address,int24,int24,bytes32)",
            poolIdWord,
            AbiEncoder.EncodeAddress(contracts.PositionManager),
            AbiEncoder.EncodeInt24(tickLower),
            AbiEncoder.EncodeInt24(tickUpper),
            saltWord);
        var feeGrowthCall = AbiEncoder.EncodeCall(
            "getFeeGrowthInside(bytes32,int24,int24)",
            poolIdWord,
            AbiEncoder.EncodeInt24(tickLower),
            AbiEncoder.EncodeInt24(tickUpper));

        EvmRpcCall[] stateCalls =
        [
            new(contracts.StateView, slot0Call),
            new(contracts.StateView, posInfoCall),
            new(contracts.StateView, feeGrowthCall)
        ];
        var stateResults = await _rpcClient.EthCallBatchAsync(network, stateCalls, customRpcUrl, ct);
        if (stateResults is not { Count: > 0 })
        {
            stateResults = await Task.WhenAll(stateCalls.Select(c =>
                _rpcClient.EthCallAsync(network, c.ContractAddress, c.CallDataHex, customRpcUrl, ct)));
        }

        var slot0Data = stateResults[0];
        var sqrtPriceX96 = AbiDecoder.DecodeUint256(slot0Data, 0);
        var currentTick = AbiDecoder.DecodeInt24(slot0Data, 1);

        var posInfoData = stateResults[1];
        var liquidity = AbiDecoder.DecodeUint128(posInfoData, 0);
        var feeGrowthInside0Last = AbiDecoder.DecodeUint256(posInfoData, 1);
        var feeGrowthInside1Last = AbiDecoder.DecodeUint256(posInfoData, 2);

        var feeGrowthData = stateResults[2];
        var feeGrowthInside0 = AbiDecoder.DecodeUint256(feeGrowthData, 0);
        var feeGrowthInside1 = AbiDecoder.DecodeUint256(feeGrowthData, 1);

        var uncollected0 = ConcentratedLiquidityMath.ComputeUncollectedFees(liquidity, feeGrowthInside0, feeGrowthInside0Last, BigInteger.Zero);
        var uncollected1 = ConcentratedLiquidityMath.ComputeUncollectedFees(liquidity, feeGrowthInside1, feeGrowthInside1Last, BigInteger.Zero);

        return new RawLiquidityPoolPosition(
            Token0Address: currency0,
            Token1Address: currency1,
            FeeTierBps: fee,
            TickLower: tickLower,
            TickUpper: tickUpper,
            CurrentTick: currentTick,
            SqrtPriceX96: sqrtPriceX96,
            Liquidity: liquidity,
            UncollectedFees0Raw: uncollected0,
            UncollectedFees1Raw: uncollected1);
    }

    internal static int UnpackSignedInt24(int raw24)
    {
        var masked = raw24 & 0xFFFFFF;
        return (masked & 0x800000) != 0 ? masked | unchecked((int)0xFF000000) : masked;
    }
}
