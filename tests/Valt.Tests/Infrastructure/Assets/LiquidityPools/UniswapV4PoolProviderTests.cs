using System.Numerics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Math;
using Valt.Infra.Modules.Assets.LiquidityPools.Providers;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class UniswapV4PoolProviderTests
{
    [Test]
    public async Task FetchRawPositionAsync_UnpacksNegativeTicksAndNativeEthCurrency()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var contracts = ChainRegistry.GetUniswapV4Contracts(LiquidityPoolNetwork.Base);
        const string nativeEth = "0x0000000000000000000000000000000000000000";
        const string usdc = "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913";
        const string noHooks = "0x0000000000000000000000000000000000000000";

        var tickLower = -200000;
        var tickUpper = -180000;
        var currentTick = -190000;
        var q128 = BigInteger.One << 128;
        var liquidity = new BigInteger(500_000_000L);
        var sqrtPriceX96 = ConcentratedLiquidityMath.GetSqrtRatioAtTick(currentTick);

        // Pack PositionInfo: bits 0-7 = 0, bits 8-31 = tickLower (24-bit), bits 32-55 = tickUpper (24-bit)
        BigInteger packedInfo =
            ((BigInteger)(tickLower & 0xFFFFFF) << 8) |
            ((BigInteger)(tickUpper & 0xFFFFFF) << 32);

        var poolAndPosResponse = AbiEncoder.ConcatWords(
            AbiEncoder.EncodeAddress(nativeEth),
            AbiEncoder.EncodeAddress(usdc),
            AbiEncoder.EncodeUint24(3000),
            AbiEncoder.EncodeInt24(60),
            AbiEncoder.EncodeAddress(noHooks),
            AbiEncoder.EncodeUint256(packedInfo));

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, contracts.PositionManager, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(poolAndPosResponse);

        var slot0Sel = Keccak256.GetFunctionSelector("getSlot0(bytes32)");
        var posInfoSel = Keccak256.GetFunctionSelector("getPositionInfo(bytes32,address,int24,int24,bytes32)");
        var fgSel = Keccak256.GetFunctionSelector("getFeeGrowthInside(bytes32,int24,int24)");

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, contracts.StateView, Arg.Is<string>(d => d.StartsWith(slot0Sel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(AbiEncoder.EncodeUint256(sqrtPriceX96), AbiEncoder.EncodeInt24(currentTick)));

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, contracts.StateView, Arg.Is<string>(d => d.StartsWith(posInfoSel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(
                AbiEncoder.EncodeUint256(liquidity),
                AbiEncoder.EncodeUint256(5 * q128),
                AbiEncoder.EncodeUint256(8 * q128)));

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, contracts.StateView, Arg.Is<string>(d => d.StartsWith(fgSel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(
                AbiEncoder.EncodeUint256(6 * q128),
                AbiEncoder.EncodeUint256(11 * q128)));

        var provider = new UniswapV4PoolProvider(rpc, NullLogger<UniswapV4PoolProvider>.Instance);
        var raw = await provider.FetchRawPositionAsync(LiquidityPoolNetwork.Base, "98765");

        Assert.That(raw, Is.Not.Null);
        Assert.That(raw!.Token0Address, Is.EqualTo(nativeEth));
        Assert.That(raw.Token1Address, Is.EqualTo(usdc));
        Assert.That(raw.TickLower, Is.EqualTo(-200000));
        Assert.That(raw.TickUpper, Is.EqualTo(-180000));
        Assert.That(raw.CurrentTick, Is.EqualTo(-190000));
        Assert.That(raw.Liquidity, Is.EqualTo(liquidity));
        Assert.That(raw.UncollectedFees0Raw, Is.EqualTo(liquidity));       // delta = 1 * Q128
        Assert.That(raw.UncollectedFees1Raw, Is.EqualTo(3 * liquidity));   // delta = 3 * Q128
    }
}
