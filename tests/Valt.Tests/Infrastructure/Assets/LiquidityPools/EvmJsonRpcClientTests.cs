using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Valt.Core.Modules.Assets;
using Valt.Infra;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class EvmJsonRpcClientTests
{
    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string, Task<HttpResponseMessage>> _handler;

        public FakeHttpMessageHandler(Func<HttpRequestMessage, string, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : string.Empty;
            return await _handler(request, body);
        }
    }

    private static EvmJsonRpcClient CreateClient(Func<HttpRequestMessage, string, Task<HttpResponseMessage>> handler)
    {
        var httpClient = new HttpClient(new FakeHttpMessageHandler(handler));
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.LiquidityPoolRpc).Returns(httpClient);
        return new EvmJsonRpcClient(factory, NullLogger<EvmJsonRpcClient>.Instance);
    }

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    [Test]
    public async Task EthCallBatchAsync_SendsSingleArrayRequestAndReturnsResultsInRequestOrder()
    {
        var requestCount = 0;
        string? capturedBody = null;

        var client = CreateClient((_, body) =>
        {
            Interlocked.Increment(ref requestCount);
            capturedBody = body;
            // Return items out of order: id 3, id 1, id 2
            return Task.FromResult(JsonResponse("""
                [
                  {"jsonrpc":"2.0","id":3,"result":"0x03"},
                  {"jsonrpc":"2.0","id":1,"result":"0x01"},
                  {"jsonrpc":"2.0","id":2,"result":"0x02"}
                ]
                """));
        });

        var calls = new List<EvmRpcCall>
        {
            new("0x0000000000000000000000000000000000000001", "0xaa"),
            new("0x0000000000000000000000000000000000000002", "0xbb"),
            new("0x0000000000000000000000000000000000000003", "0xcc")
        };

        var results = await client.EthCallBatchAsync(LiquidityPoolNetwork.Base, calls);

        Assert.That(requestCount, Is.EqualTo(1));
        Assert.That(results, Has.Count.EqualTo(3));
        Assert.That(results[0], Is.EqualTo(new byte[] { 0x01 }));
        Assert.That(results[1], Is.EqualTo(new byte[] { 0x02 }));
        Assert.That(results[2], Is.EqualTo(new byte[] { 0x03 }));

        using var doc = JsonDocument.Parse(capturedBody!);
        Assert.That(doc.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(doc.RootElement.GetArrayLength(), Is.EqualTo(3));
    }

    [Test]
    public void EthCallAsync_ExecutionRevertCode3_ShortCircuitsWithoutRetryingFallbacks()
    {
        var requestCount = 0;

        var client = CreateClient((_, _) =>
        {
            Interlocked.Increment(ref requestCount);
            return Task.FromResult(JsonResponse("""
                {"jsonrpc":"2.0","id":1,"error":{"code":3,"message":"Invalid token ID"}}
                """));
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await client.EthCallAsync(LiquidityPoolNetwork.Base, "0x1234", "0xabcd"));

        Assert.That(requestCount, Is.EqualTo(1));
    }

    [Test]
    public void EthCallBatchAsync_ExecutionRevertMessage_ShortCircuitsWithoutRetryingFallbacks()
    {
        var requestCount = 0;

        var client = CreateClient((_, _) =>
        {
            Interlocked.Increment(ref requestCount);
            return Task.FromResult(JsonResponse("""
                [
                  {"jsonrpc":"2.0","id":1,"result":"0x01"},
                  {"jsonrpc":"2.0","id":2,"error":{"code":-32000,"message":"execution reverted: missing pool"}}
                ]
                """));
        });

        var calls = new List<EvmRpcCall>
        {
            new("0x0000000000000000000000000000000000000001", "0xaa"),
            new("0x0000000000000000000000000000000000000002", "0xbb")
        };

        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await client.EthCallBatchAsync(LiquidityPoolNetwork.Base, calls));

        Assert.That(requestCount, Is.EqualTo(1));
    }

    [Test]
    public async Task EthCallAsync_TracksLastHealthyEndpointPerNetwork()
    {
        var requestedUrls = new List<string>();
        var defaults = ChainRegistry.GetDefaultRpcUrls(LiquidityPoolNetwork.Base);

        var client = CreateClient((req, _) =>
        {
            var url = req.RequestUri!.ToString().TrimEnd('/');
            requestedUrls.Add(url);

            // Fail first default URL, succeed on second default URL
            if (url == defaults[0])
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

            return Task.FromResult(JsonResponse("""{"jsonrpc":"2.0","id":1,"result":"0xab"}"""));
        });

        var first = await client.EthCallAsync(LiquidityPoolNetwork.Base, "0x1234", "0x01");
        Assert.That(first, Is.EqualTo(new byte[] { 0xab }));
        Assert.That(requestedUrls, Is.EqualTo(new[] { defaults[0], defaults[1] }));

        requestedUrls.Clear();

        var second = await client.EthCallAsync(LiquidityPoolNetwork.Base, "0x1234", "0x02");
        Assert.That(second, Is.EqualTo(new byte[] { 0xab }));
        Assert.That(requestedUrls, Is.EqualTo(new[] { defaults[1] }));
    }

    [Test]
    public async Task EthCallBatchAsync_Http400BatchRejection_FallsBackToParallelSingleCallsOnSameEndpoint()
    {
        var requestedUrls = new List<string>();
        var defaults = ChainRegistry.GetDefaultRpcUrls(LiquidityPoolNetwork.Base);

        var client = CreateClient((req, body) =>
        {
            requestedUrls.Add(req.RequestUri!.ToString().TrimEnd('/'));
            if (body.TrimStart().StartsWith('['))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));

            using var doc = JsonDocument.Parse(body);
            var data = doc.RootElement.GetProperty("params")[0].GetProperty("data").GetString();
            var resultHex = data == "0xaa" ? "0x11" : "0x22";
            return Task.FromResult(JsonResponse($$"""{"jsonrpc":"2.0","id":1,"result":"{{resultHex}}"}"""));
        });

        var calls = new List<EvmRpcCall>
        {
            new("0x0000000000000000000000000000000000000001", "0xaa"),
            new("0x0000000000000000000000000000000000000002", "0xbb")
        };

        var results = await client.EthCallBatchAsync(LiquidityPoolNetwork.Base, calls);

        Assert.That(results, Has.Count.EqualTo(2));
        Assert.That(results[0], Is.EqualTo(new byte[] { 0x11 }));
        Assert.That(results[1], Is.EqualTo(new byte[] { 0x22 }));
        Assert.That(requestedUrls, Has.All.EqualTo(defaults[0]));
        Assert.That(requestedUrls, Has.Count.EqualTo(3));
    }
}
