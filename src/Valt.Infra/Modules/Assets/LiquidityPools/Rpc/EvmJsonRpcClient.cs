using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Valt.Core.Modules.Assets;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

internal sealed class EvmJsonRpcClient : IEvmJsonRpcClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<EvmJsonRpcClient> _logger;
    private readonly ConcurrentDictionary<LiquidityPoolNetwork, string> _lastHealthyRpc = new();

    public EvmJsonRpcClient(IHttpClientFactory httpClientFactory, ILogger<EvmJsonRpcClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<byte[]> EthCallAsync(
        LiquidityPoolNetwork network,
        string contractAddress,
        string callDataHex,
        string? customRpcUrl = null,
        CancellationToken ct = default)
    {
        Exception? lastException = null;
        var client = _httpClientFactory.CreateClient(HttpClientNames.LiquidityPoolRpc);
        var trackHealthy = string.IsNullOrWhiteSpace(customRpcUrl);

        foreach (var rpcUrl in GetOrderedEndpoints(network, customRpcUrl))
        {
            var isExecutionRevert = false;
            try
            {
                var result = await EthCallSingleEndpointAsync(
                    client,
                    network,
                    rpcUrl,
                    contractAddress,
                    callDataHex,
                    () => isExecutionRevert = true,
                    ct);

                if (trackHealthy)
                    _lastHealthyRpc[network] = rpcUrl;

                return result;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (!isExecutionRevert)
            {
                _logger.LogWarning(ex, "[EvmJsonRpcClient] RPC {RpcUrl} failed on {Network}, trying next endpoint", rpcUrl, network);
                lastException = ex;
            }
        }

        throw new InvalidOperationException(
            $"All RPC endpoints failed for {network} call to {contractAddress}",
            lastException);
    }

    public async Task<IReadOnlyList<byte[]>> EthCallBatchAsync(
        LiquidityPoolNetwork network,
        IReadOnlyList<EvmRpcCall> calls,
        string? customRpcUrl = null,
        CancellationToken ct = default)
    {
        if (calls.Count == 0)
            return Array.Empty<byte[]>();

        var payload = new object[calls.Count];
        for (var i = 0; i < calls.Count; i++)
        {
            payload[i] = new
            {
                jsonrpc = "2.0",
                id = i + 1,
                method = "eth_call",
                @params = new object[]
                {
                    new { to = calls[i].ContractAddress, data = calls[i].CallDataHex },
                    "latest"
                }
            };
        }

        Exception? lastException = null;
        var client = _httpClientFactory.CreateClient(HttpClientNames.LiquidityPoolRpc);
        var trackHealthy = string.IsNullOrWhiteSpace(customRpcUrl);

        foreach (var rpcUrl in GetOrderedEndpoints(network, customRpcUrl))
        {
            var isExecutionRevert = false;
            try
            {
                using var response = await client.PostAsJsonAsync(rpcUrl, payload, ct);

                if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnsupportedMediaType)
                {
                    _logger.LogWarning("[EvmJsonRpcClient] RPC {RpcUrl} rejected batch with HTTP {StatusCode} for {Network}, falling back to parallel eth_call",
                        rpcUrl, (int)response.StatusCode, network);
                    var fallbackResults = await EthCallParallelSingleEndpointAsync(
                        client, network, rpcUrl, calls, () => isExecutionRevert = true, ct);
                    if (trackHealthy)
                        _lastHealthyRpc[network] = rpcUrl;
                    return fallbackResults;
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("[EvmJsonRpcClient] RPC {RpcUrl} returned HTTP {StatusCode} for {Network}",
                        rpcUrl, (int)response.StatusCode, network);
                    lastException = new HttpRequestException($"RPC returned HTTP {(int)response.StatusCode}");
                    continue;
                }

                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                var root = doc.RootElement;

                if (root.ValueKind != JsonValueKind.Array)
                {
                    _logger.LogWarning("[EvmJsonRpcClient] RPC {RpcUrl} returned non-array batch response for {Network}, falling back to parallel eth_call",
                        rpcUrl, network);
                    var fallbackResults = await EthCallParallelSingleEndpointAsync(
                        client, network, rpcUrl, calls, () => isExecutionRevert = true, ct);
                    if (trackHealthy)
                        _lastHealthyRpc[network] = rpcUrl;
                    return fallbackResults;
                }

                var results = new byte[calls.Count][];
                var seen = new bool[calls.Count];

                foreach (var item in root.EnumerateArray())
                {
                    if (!item.TryGetProperty("id", out var idEl) ||
                        idEl.ValueKind != JsonValueKind.Number ||
                        !idEl.TryGetInt32(out var id))
                    {
                        throw new InvalidOperationException($"RPC {rpcUrl} batch item missing integer id");
                    }

                    var index = id - 1;
                    if (index < 0 || index >= calls.Count || seen[index])
                    {
                        throw new InvalidOperationException($"RPC {rpcUrl} batch item has invalid or duplicate id {id}");
                    }

                    if (item.TryGetProperty("error", out var errorEl) && errorEl.ValueKind != JsonValueKind.Null)
                    {
                        var message = ExtractErrorMessage(errorEl);
                        if (IsExecutionRevert(errorEl, message))
                        {
                            isExecutionRevert = true;
                            _logger.LogWarning("[EvmJsonRpcClient] RPC {RpcUrl} execution reverted on {Network}: {Message}",
                                rpcUrl, network, message);
                            throw new InvalidOperationException($"RPC execution reverted on {rpcUrl}: {message}");
                        }

                        throw new InvalidOperationException($"RPC error from {rpcUrl}: {message}");
                    }

                    if (!item.TryGetProperty("result", out var resultEl) || resultEl.ValueKind != JsonValueKind.String)
                    {
                        throw new InvalidOperationException($"RPC {rpcUrl} batch item {id} returned missing or non-string result");
                    }

                    results[index] = AbiDecoder.FromHex(resultEl.GetString() ?? "0x");
                    seen[index] = true;
                }

                for (var i = 0; i < calls.Count; i++)
                {
                    if (!seen[i])
                        throw new InvalidOperationException($"RPC {rpcUrl} batch response missing id {i + 1}");
                }

                if (trackHealthy)
                    _lastHealthyRpc[network] = rpcUrl;

                return results;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (!isExecutionRevert)
            {
                _logger.LogWarning(ex, "[EvmJsonRpcClient] Batch RPC {RpcUrl} failed on {Network}, trying next endpoint", rpcUrl, network);
                lastException = ex;
            }
        }

        throw new InvalidOperationException(
            $"All RPC endpoints failed for {network} batch call ({calls.Count} calls)",
            lastException);
    }

    private IEnumerable<string> GetOrderedEndpoints(LiquidityPoolNetwork network, string? customRpcUrl)
    {
        var trimmedCustom = string.IsNullOrWhiteSpace(customRpcUrl) ? null : customRpcUrl.Trim();
        if (trimmedCustom is not null)
            yield return trimmedCustom;

        string? lastHealthy = null;
        if (trimmedCustom is null && _lastHealthyRpc.TryGetValue(network, out lastHealthy))
            yield return lastHealthy;

        foreach (var url in ChainRegistry.GetDefaultRpcUrls(network))
        {
            if (lastHealthy is not null && string.Equals(url, lastHealthy, StringComparison.Ordinal))
                continue;

            yield return url;
        }
    }

    private async Task<byte[]> EthCallSingleEndpointAsync(
        HttpClient client,
        LiquidityPoolNetwork network,
        string rpcUrl,
        string contractAddress,
        string callDataHex,
        Action markExecutionRevert,
        CancellationToken ct)
    {
        var payload = new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "eth_call",
            @params = new object[]
            {
                new { to = contractAddress, data = callDataHex },
                "latest"
            }
        };

        using var response = await client.PostAsJsonAsync(rpcUrl, payload, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"RPC returned HTTP {(int)response.StatusCode}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        if (root.TryGetProperty("error", out var errorEl) && errorEl.ValueKind != JsonValueKind.Null)
        {
            var message = ExtractErrorMessage(errorEl);
            if (IsExecutionRevert(errorEl, message))
            {
                markExecutionRevert();
                _logger.LogWarning("[EvmJsonRpcClient] RPC {RpcUrl} execution reverted on {Network}: {Message}",
                    rpcUrl, network, message);
                throw new InvalidOperationException($"RPC execution reverted on {rpcUrl}: {message}");
            }

            throw new InvalidOperationException($"RPC error from {rpcUrl}: {message}");
        }

        if (!root.TryGetProperty("result", out var resultEl) || resultEl.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException($"RPC {rpcUrl} returned missing or non-string result");
        }

        var hex = resultEl.GetString() ?? "0x";
        return AbiDecoder.FromHex(hex);
    }

    private async Task<IReadOnlyList<byte[]>> EthCallParallelSingleEndpointAsync(
        HttpClient client,
        LiquidityPoolNetwork network,
        string rpcUrl,
        IReadOnlyList<EvmRpcCall> calls,
        Action markExecutionRevert,
        CancellationToken ct)
    {
        var tasks = new Task<byte[]>[calls.Count];
        for (var i = 0; i < calls.Count; i++)
        {
            tasks[i] = EthCallSingleEndpointAsync(
                client,
                network,
                rpcUrl,
                calls[i].ContractAddress,
                calls[i].CallDataHex,
                markExecutionRevert,
                ct);
        }

        return await Task.WhenAll(tasks);
    }

    private static string? ExtractErrorMessage(JsonElement errorEl)
    {
        return errorEl.TryGetProperty("message", out var msgEl) && msgEl.ValueKind == JsonValueKind.String
            ? msgEl.GetString()
            : errorEl.ToString();
    }

    private static bool IsExecutionRevert(JsonElement errorEl, string? message)
    {
        if (errorEl.TryGetProperty("code", out var codeEl) &&
            codeEl.ValueKind == JsonValueKind.Number &&
            codeEl.TryGetInt32(out var code) &&
            code == 3)
        {
            return true;
        }

        return message is not null &&
               message.Contains("execution reverted", StringComparison.OrdinalIgnoreCase);
    }
}
