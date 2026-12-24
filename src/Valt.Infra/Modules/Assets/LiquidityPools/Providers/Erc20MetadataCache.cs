using System.Collections.Concurrent;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Providers;

internal sealed record Erc20Metadata(string Symbol, int Decimals);

internal sealed class Erc20MetadataCache
{
    private const string NativeAddress = "0x0000000000000000000000000000000000000000";

    private readonly IEvmJsonRpcClient _rpcClient;
    private readonly ConcurrentDictionary<(LiquidityPoolNetwork Network, string Address), Task<Erc20Metadata>> _cache = new();

    public Erc20MetadataCache(IEvmJsonRpcClient rpcClient)
    {
        _rpcClient = rpcClient;
    }

    public async Task<Erc20Metadata> GetMetadataAsync(
        LiquidityPoolNetwork network,
        string tokenAddress,
        string? customRpcUrl = null,
        CancellationToken ct = default)
    {
        var normalized = tokenAddress.Trim().ToLowerInvariant();
        if (normalized == NativeAddress)
        {
            var nativeSymbol = network == LiquidityPoolNetwork.Polygon ? "POL" : "ETH";
            return new Erc20Metadata(nativeSymbol, 18);
        }

        var key = (network, normalized);
        var task = _cache.GetOrAdd(key, _ => FetchMetadataAsync(network, normalized, customRpcUrl));

        try
        {
            return ct.CanBeCanceled ? await task.WaitAsync(ct) : await task;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested && !task.IsFaulted && !task.IsCanceled)
        {
            throw;
        }
        catch
        {
            _cache.TryRemove(new KeyValuePair<(LiquidityPoolNetwork, string), Task<Erc20Metadata>>(key, task));
            throw;
        }
    }

    private async Task<Erc20Metadata> FetchMetadataAsync(
        LiquidityPoolNetwork network,
        string normalizedAddress,
        string? customRpcUrl)
    {
        var symbolCall = AbiEncoder.EncodeCall("symbol()");
        var decimalsCall = AbiEncoder.EncodeCall("decimals()");

        EvmRpcCall[] calls =
        [
            new(normalizedAddress, symbolCall),
            new(normalizedAddress, decimalsCall)
        ];

        var results = await _rpcClient.EthCallBatchAsync(network, calls, customRpcUrl, CancellationToken.None);
        if (results is not { Count: >= 2 })
        {
            results = await Task.WhenAll(
                _rpcClient.EthCallAsync(network, normalizedAddress, symbolCall, customRpcUrl, CancellationToken.None),
                _rpcClient.EthCallAsync(network, normalizedAddress, decimalsCall, customRpcUrl, CancellationToken.None));
        }

        var symbol = AbiDecoder.DecodeString(results[0]);
        if (string.IsNullOrWhiteSpace(symbol))
            symbol = normalizedAddress[..8];

        var decimals = results[1].Length >= 32
            ? (int)AbiDecoder.DecodeUint256(results[1], 0)
            : 18;

        return new Erc20Metadata(symbol, decimals);
    }
}
