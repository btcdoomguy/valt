using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Providers;

internal sealed record Erc20Metadata(string Symbol, int Decimals);

internal sealed class Erc20MetadataCache
{
    private const string NativeAddress = "0x0000000000000000000000000000000000000000";

    private readonly IEvmJsonRpcClient _rpcClient;
    private readonly Lock _lock = new();
    private readonly Dictionary<(LiquidityPoolNetwork Network, string Address), Erc20Metadata> _cache = new();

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
        lock (_lock)
        {
            if (_cache.TryGetValue(key, out var cached))
                return cached;
        }

        var symbolTask = _rpcClient.EthCallAsync(network, normalized, AbiEncoder.EncodeCall("symbol()"), customRpcUrl, ct);
        var decimalsTask = _rpcClient.EthCallAsync(network, normalized, AbiEncoder.EncodeCall("decimals()"), customRpcUrl, ct);
        await Task.WhenAll(symbolTask, decimalsTask);

        var symbol = AbiDecoder.DecodeString(symbolTask.Result);
        if (string.IsNullOrWhiteSpace(symbol))
            symbol = normalized[..8];

        var decimals = decimalsTask.Result.Length >= 32
            ? (int)AbiDecoder.DecodeUint256(decimalsTask.Result, 0)
            : 18;

        var metadata = new Erc20Metadata(symbol, decimals);
        lock (_lock)
        {
            _cache[key] = metadata;
        }

        return metadata;
    }
}
