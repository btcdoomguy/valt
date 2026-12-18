using System.Numerics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Math;
using Valt.Infra.Modules.Assets.LiquidityPools.Providers;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class UniswapV3PoolProviderTests
{
    [Test]
    public async Task FetchRawPositionAsync_DecodesBaseCbBtcUsdcPositionAndComputesUncollectedFees()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var contracts = ChainRegistry.GetUniswapV3Contracts(LiquidityPoolNetwork.Base);
        const string cbBtc = "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf";
        const string usdc = "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913";
        const string pool = "0xfbb6eed8e7aa03b138556eedaf5d271a5e1e43ef";

        var q128 = BigInteger.One << 128;
        var liquidity = new BigInteger(2_000_000_000L);
        var sqrtPriceX96 = ConcentratedLiquidityMath.GetSqrtRatioAtTick(66000);

        // positions(uint256) response (12 words)
        var posResponse = AbiEncoder.ConcatWords(
            AbiEncoder.EncodeUint256(0),              // nonce
            AbiEncoder.EncodeAddress(pool),           // operator
            AbiEncoder.EncodeAddress(cbBtc),          // token0
            AbiEncoder.EncodeAddress(usdc),           // token1
            AbiEncoder.EncodeUint24(500),             // fee = 0.05%
            AbiEncoder.EncodeInt24(60000),            // tickLower
            AbiEncoder.EncodeInt24(70000),            // tickUpper
            AbiEncoder.EncodeUint256(liquidity),      // liquidity
            AbiEncoder.EncodeUint256(10 * q128),      // feeGrowthInside0Last
            AbiEncoder.EncodeUint256(20 * q128),      // feeGrowthInside1Last
            AbiEncoder.EncodeUint256(500),            // tokensOwed0
            AbiEncoder.EncodeUint256(1000));          // tokensOwed1

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, contracts.NonfungiblePositionManager, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(posResponse);

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, contracts.Factory, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeAddress(pool));

        var slot0Sel = Keccak256.GetFunctionSelector("slot0()");
        var fg0Sel = Keccak256.GetFunctionSelector("feeGrowthGlobal0X128()");
        var fg1Sel = Keccak256.GetFunctionSelector("feeGrowthGlobal1X128()");
        var ticksSel = Keccak256.GetFunctionSelector("ticks(int24)");

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, pool, Arg.Is<string>(d => d.StartsWith(slot0Sel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(AbiEncoder.EncodeUint256(sqrtPriceX96), AbiEncoder.EncodeInt24(66000)));

        // Global fee growth = 15*Q128 and 25*Q128; outside = 2*Q128 lower and 1*Q128 upper -> inside = 12*Q128 and 22*Q128
        // delta = 2*Q128 each -> accrued = 2 * liquidity = 4_000_000_000
        rpc.EthCallAsync(LiquidityPoolNetwork.Base, pool, Arg.Is<string>(d => d.StartsWith(fg0Sel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeUint256(15 * q128));
        rpc.EthCallAsync(LiquidityPoolNetwork.Base, pool, Arg.Is<string>(d => d.StartsWith(fg1Sel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeUint256(25 * q128));

        var tickLowerCall = AbiEncoder.EncodeCall("ticks(int24)", AbiEncoder.EncodeInt24(60000));
        var tickUpperCall = AbiEncoder.EncodeCall("ticks(int24)", AbiEncoder.EncodeInt24(70000));

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, pool, tickLowerCall, null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(
                AbiEncoder.EncodeUint256(0), AbiEncoder.EncodeUint256(0),
                AbiEncoder.EncodeUint256(2 * q128), AbiEncoder.EncodeUint256(2 * q128)));

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, pool, tickUpperCall, null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(
                AbiEncoder.EncodeUint256(0), AbiEncoder.EncodeUint256(0),
                AbiEncoder.EncodeUint256(1 * q128), AbiEncoder.EncodeUint256(1 * q128)));

        var provider = new UniswapV3PoolProvider(rpc, NullLogger<UniswapV3PoolProvider>.Instance);
        var raw = await provider.FetchRawPositionAsync(LiquidityPoolNetwork.Base, "1234567");

        Assert.That(raw, Is.Not.Null);
        Assert.That(raw!.Token0Address, Is.EqualTo(cbBtc));
        Assert.That(raw.Token1Address, Is.EqualTo(usdc));
        Assert.That(raw.FeeTierBps, Is.EqualTo(500));
        Assert.That(raw.TickLower, Is.EqualTo(60000));
        Assert.That(raw.TickUpper, Is.EqualTo(70000));
        Assert.That(raw.CurrentTick, Is.EqualTo(66000));
        Assert.That(raw.Liquidity, Is.EqualTo(liquidity));
        Assert.That(raw.UncollectedFees0Raw, Is.EqualTo(new BigInteger(4_000_000_500L)));
        Assert.That(raw.UncollectedFees1Raw, Is.EqualTo(new BigInteger(4_000_001_000L)));
    }
}
