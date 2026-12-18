using Valt.Core.Modules.Assets;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

internal interface IEvmJsonRpcClient
{
    Task<byte[]> EthCallAsync(
        LiquidityPoolNetwork network,
        string contractAddress,
        string callDataHex,
        string? customRpcUrl = null,
        CancellationToken ct = default);
}
