using Valt.Core.Modules.Assets;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

internal sealed record EvmRpcCall(string ContractAddress, string CallDataHex);

internal interface IEvmJsonRpcClient
{
    Task<byte[]> EthCallAsync(
        LiquidityPoolNetwork network,
        string contractAddress,
        string callDataHex,
        string? customRpcUrl = null,
        CancellationToken ct = default);

    async Task<IReadOnlyList<byte[]>> EthCallBatchAsync(
        LiquidityPoolNetwork network,
        IReadOnlyList<EvmRpcCall> calls,
        string? customRpcUrl = null,
        CancellationToken ct = default)
    {
        return await Task.WhenAll(calls.Select(c =>
            EthCallAsync(network, c.ContractAddress, c.CallDataHex, customRpcUrl, ct)));
    }
}
