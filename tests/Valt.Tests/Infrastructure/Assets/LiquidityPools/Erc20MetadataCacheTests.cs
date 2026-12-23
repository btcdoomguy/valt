using System.Text;
using NSubstitute;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Providers;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class Erc20MetadataCacheTests
{
    private static byte[] EncodeBytes32String(string text)
    {
        var buffer = new byte[32];
        Encoding.UTF8.GetBytes(text, buffer);
        return buffer;
    }

    [Test]
    public async Task GetMetadataAsync_ConcurrentCallsSameTokenDifferentCasing_CoalescesIntoSingleRpcBatch()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var tcs = new TaskCompletionSource<IReadOnlyList<byte[]>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callCount = 0;

        rpc.EthCallBatchAsync(
                LiquidityPoolNetwork.Base,
                Arg.Any<IReadOnlyList<EvmRpcCall>>(),
                null,
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref callCount);
                return tcs.Task;
            });

        var cache = new Erc20MetadataCache(rpc);

        var task1 = cache.GetMetadataAsync(LiquidityPoolNetwork.Base, "0x833589FCD6EDB6E08F4C7C32D4F71B54BDA02913");
        var task2 = cache.GetMetadataAsync(LiquidityPoolNetwork.Base, "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913");

        tcs.SetResult([EncodeBytes32String("USDC"), AbiEncoder.EncodeUint256(6)]);

        var results = await Task.WhenAll(task1, task2);

        Assert.That(callCount, Is.EqualTo(1));
        Assert.That(results[0], Is.EqualTo(new Erc20Metadata("USDC", 6)));
        Assert.That(results[1], Is.EqualTo(new Erc20Metadata("USDC", 6)));
    }

    [Test]
    public async Task GetMetadataAsync_FailedLookup_EvictsFaultedTaskAndRetriesOnNextCall()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var callCount = 0;

        rpc.EthCallBatchAsync(
                LiquidityPoolNetwork.Base,
                Arg.Any<IReadOnlyList<EvmRpcCall>>(),
                null,
                Arg.Any<CancellationToken>())
            .Returns<IReadOnlyList<byte[]>>(_ =>
            {
                var attempt = Interlocked.Increment(ref callCount);
                if (attempt == 1)
                    throw new InvalidOperationException("Transient RPC failure");

                return [EncodeBytes32String("WETH"), AbiEncoder.EncodeUint256(18)];
            });

        var cache = new Erc20MetadataCache(rpc);
        const string weth = "0x4200000000000000000000000000000000000006";

        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await cache.GetMetadataAsync(LiquidityPoolNetwork.Base, weth));

        var recovered = await cache.GetMetadataAsync(LiquidityPoolNetwork.Base, weth);

        Assert.That(callCount, Is.EqualTo(2));
        Assert.That(recovered, Is.EqualTo(new Erc20Metadata("WETH", 18)));
    }
}
