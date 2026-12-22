using Microsoft.Extensions.Logging;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Providers;

internal abstract class SlipstreamPoolProvider : V3StylePoolProviderBase
{
    protected SlipstreamPoolProvider(IEvmJsonRpcClient rpcClient, ILogger logger)
        : base(rpcClient, logger) { }

    protected override bool QueryPoolFeeSeparately => true;

    protected override (string CallData, int PositionWordValue) BuildGetPoolCall(
        string token0,
        string token1,
        byte[] positionsData)
    {
        // Slipstream NFPM.positions() word 4 is int24 tickSpacing (instead of uint24 fee)
        var tickSpacing = AbiDecoder.DecodeInt24(positionsData, 4);
        var callData = AbiEncoder.EncodeCall(
            "getPool(address,address,int24)",
            AbiEncoder.EncodeAddress(token0),
            AbiEncoder.EncodeAddress(token1),
            AbiEncoder.EncodeInt24(tickSpacing));
        return (callData, tickSpacing);
    }
}

internal sealed class AerodromeSlipstreamPoolProvider : SlipstreamPoolProvider
{
    public override LiquidityPoolProtocol Protocol => LiquidityPoolProtocol.AerodromeSlipstream;

    public AerodromeSlipstreamPoolProvider(IEvmJsonRpcClient rpcClient, ILogger<AerodromeSlipstreamPoolProvider> logger)
        : base(rpcClient, logger) { }
}

internal sealed class VelodromeSlipstreamPoolProvider : SlipstreamPoolProvider
{
    public override LiquidityPoolProtocol Protocol => LiquidityPoolProtocol.VelodromeSlipstream;

    public VelodromeSlipstreamPoolProvider(IEvmJsonRpcClient rpcClient, ILogger<VelodromeSlipstreamPoolProvider> logger)
        : base(rpcClient, logger) { }
}
