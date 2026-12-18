using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Valt.Core.Modules.Assets;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

internal sealed class EvmJsonRpcClient : IEvmJsonRpcClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<EvmJsonRpcClient> _logger;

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
        var endpoints = new List<string>();
        if (!string.IsNullOrWhiteSpace(customRpcUrl))
            endpoints.Add(customRpcUrl.Trim());

        endpoints.AddRange(ChainRegistry.GetDefaultRpcUrls(network));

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

        Exception? lastException = null;
        var client = _httpClientFactory.CreateClient(HttpClientNames.LiquidityPoolRpc);

        foreach (var rpcUrl in endpoints)
        {
            try
            {
                using var response = await client.PostAsJsonAsync(rpcUrl, payload, ct);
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

                if (root.TryGetProperty("error", out var errorEl) && errorEl.ValueKind != JsonValueKind.Null)
                {
                    var message = errorEl.TryGetProperty("message", out var msgEl) ? msgEl.GetString() : errorEl.ToString();
                    // Execution reverts (e.g. invalid tokenId) shouldn't silently retry forever, but still record error
                    lastException = new InvalidOperationException($"RPC error from {rpcUrl}: {message}");
                    _logger.LogWarning("[EvmJsonRpcClient] RPC {RpcUrl} error on {Network}: {Message}", rpcUrl, network, message);
                    continue;
                }

                if (!root.TryGetProperty("result", out var resultEl) || resultEl.ValueKind != JsonValueKind.String)
                {
                    lastException = new InvalidOperationException($"RPC {rpcUrl} returned missing or non-string result");
                    continue;
                }

                var hex = resultEl.GetString() ?? "0x";
                return AbiDecoder.FromHex(hex);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[EvmJsonRpcClient] RPC {RpcUrl} failed on {Network}, trying next endpoint", rpcUrl, network);
                lastException = ex;
            }
        }

        throw new InvalidOperationException(
            $"All RPC endpoints failed for {network} call to {contractAddress}",
            lastException);
    }
}
