using System.Numerics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Math;
using Valt.Infra.Modules.Assets.LiquidityPools.Providers;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class MultiDexPoolProviderTests
{
    private const string Token0 = "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf";
    private const string Token1 = "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913";
    private const string PoolAddress = "0xfbb6eed8e7aa03b138556eedaf5d271a5e1e43ef";

    [Test]
    public async Task PancakeSwapV3_FetchRawPositionAsync_UsesPancakeContractsAndDecodesFee()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var contracts = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Base);
        SetupStandardPoolCalls(rpc, LiquidityPoolNetwork.Base, contracts, word4Bytes: AbiEncoder.EncodeUint24(2500), getPoolSig: "getPool(address,address,uint24)");

        var provider = new PancakeSwapV3PoolProvider(rpc, NullLogger<PancakeSwapV3PoolProvider>.Instance);
        var raw = await provider.FetchRawPositionAsync(LiquidityPoolNetwork.Base, "42");

        Assert.That(provider.Protocol, Is.EqualTo(LiquidityPoolProtocol.PancakeSwapV3));
        Assert.That(raw, Is.Not.Null);
        Assert.That(raw!.FeeTierBps, Is.EqualTo(2500));
        Assert.That(raw.UncollectedFees0Raw, Is.EqualTo(new BigInteger(4_000_000_500L)));
        Assert.That(raw.UncollectedFees1Raw, Is.EqualTo(new BigInteger(4_000_001_000L)));

        var expectedGetPool = AbiEncoder.EncodeCall(
            "getPool(address,address,uint24)",
            AbiEncoder.EncodeAddress(Token0),
            AbiEncoder.EncodeAddress(Token1),
            AbiEncoder.EncodeUint24(2500));
        await rpc.Received(1).EthCallAsync(LiquidityPoolNetwork.Base, contracts.Factory, expectedGetPool, null, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SushiSwapV3_FetchRawPositionAsync_UsesArbitrumContractsAndDecodesFee()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var contracts = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Arbitrum);
        SetupStandardPoolCalls(rpc, LiquidityPoolNetwork.Arbitrum, contracts, word4Bytes: AbiEncoder.EncodeUint24(3000), getPoolSig: "getPool(address,address,uint24)");

        var provider = new SushiSwapV3PoolProvider(rpc, NullLogger<SushiSwapV3PoolProvider>.Instance);
        var raw = await provider.FetchRawPositionAsync(LiquidityPoolNetwork.Arbitrum, "99");

        Assert.That(provider.Protocol, Is.EqualTo(LiquidityPoolProtocol.SushiSwapV3));
        Assert.That(raw, Is.Not.Null);
        Assert.That(raw!.FeeTierBps, Is.EqualTo(3000));
        Assert.That(raw.UncollectedFees0Raw, Is.EqualTo(new BigInteger(4_000_000_500L)));
        Assert.That(raw.UncollectedFees1Raw, Is.EqualTo(new BigInteger(4_000_001_000L)));

        await rpc.Received(1).EthCallAsync(
            LiquidityPoolNetwork.Arbitrum,
            contracts.NonfungiblePositionManager,
            Arg.Any<string>(),
            null,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task HyperSwapV3_FetchRawPositionAsync_UsesHyperEvmContractsAndDecodesFee()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var contracts = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.HyperEvm);
        SetupStandardPoolCalls(rpc, LiquidityPoolNetwork.HyperEvm, contracts, word4Bytes: AbiEncoder.EncodeUint24(3000), getPoolSig: "getPool(address,address,uint24)");

        var provider = new HyperSwapV3PoolProvider(rpc, NullLogger<HyperSwapV3PoolProvider>.Instance);
        var raw = await provider.FetchRawPositionAsync(LiquidityPoolNetwork.HyperEvm, "1234");

        Assert.That(provider.Protocol, Is.EqualTo(LiquidityPoolProtocol.HyperSwapV3));
        Assert.That(raw, Is.Not.Null);
        Assert.That(raw!.FeeTierBps, Is.EqualTo(3000));
        Assert.That(raw.UncollectedFees0Raw, Is.EqualTo(new BigInteger(4_000_000_500L)));
        Assert.That(raw.UncollectedFees1Raw, Is.EqualTo(new BigInteger(4_000_001_000L)));

        var expectedGetPool = AbiEncoder.EncodeCall(
            "getPool(address,address,uint24)",
            AbiEncoder.EncodeAddress(Token0),
            AbiEncoder.EncodeAddress(Token1),
            AbiEncoder.EncodeUint24(3000));
        await rpc.Received(1).EthCallAsync(LiquidityPoolNetwork.HyperEvm, contracts.Factory, expectedGetPool, null, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AerodromeSlipstream_FetchRawPositionAsync_DecodesTickSpacingCallsInt24GetPoolAndQueriesPoolFee()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var contracts = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Base);
        const int tickSpacing = 100;
        const uint poolFee = 420;

        SetupStandardPoolCalls(
            rpc,
            LiquidityPoolNetwork.Base,
            contracts,
            word4Bytes: AbiEncoder.EncodeInt24(tickSpacing),
            getPoolSig: "getPool(address,address,int24)");

        var feeSel = Keccak256.GetFunctionSelector("fee()");
        rpc.EthCallAsync(LiquidityPoolNetwork.Base, PoolAddress, Arg.Is<string>(d => d.StartsWith(feeSel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeUint24(poolFee));

        var provider = new AerodromeSlipstreamPoolProvider(rpc, NullLogger<AerodromeSlipstreamPoolProvider>.Instance);
        var raw = await provider.FetchRawPositionAsync(LiquidityPoolNetwork.Base, "777");

        Assert.That(provider.Protocol, Is.EqualTo(LiquidityPoolProtocol.AerodromeSlipstream));
        Assert.That(raw, Is.Not.Null);
        Assert.That(raw!.Token0Address, Is.EqualTo(Token0));
        Assert.That(raw.Token1Address, Is.EqualTo(Token1));
        Assert.That(raw.FeeTierBps, Is.EqualTo((int)poolFee));
        Assert.That(raw.TickLower, Is.EqualTo(60000));
        Assert.That(raw.TickUpper, Is.EqualTo(70000));
        Assert.That(raw.CurrentTick, Is.EqualTo(66000));
        Assert.That(raw.UncollectedFees0Raw, Is.EqualTo(new BigInteger(4_000_000_500L)));
        Assert.That(raw.UncollectedFees1Raw, Is.EqualTo(new BigInteger(4_000_001_000L)));

        var expectedGetPool = AbiEncoder.EncodeCall(
            "getPool(address,address,int24)",
            AbiEncoder.EncodeAddress(Token0),
            AbiEncoder.EncodeAddress(Token1),
            AbiEncoder.EncodeInt24(tickSpacing));
        await rpc.Received(1).EthCallAsync(LiquidityPoolNetwork.Base, contracts.Factory, expectedGetPool, null, Arg.Any<CancellationToken>());
        await rpc.Received(1).EthCallAsync(LiquidityPoolNetwork.Base, PoolAddress, feeSel, null, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task VelodromeSlipstream_FetchRawPositionAsync_UsesOptimismContractsAndQueriesPoolFee()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var contracts = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Optimism);
        const int tickSpacing = 200;
        const uint poolFee = 3000;

        SetupStandardPoolCalls(
            rpc,
            LiquidityPoolNetwork.Optimism,
            contracts,
            word4Bytes: AbiEncoder.EncodeInt24(tickSpacing),
            getPoolSig: "getPool(address,address,int24)");

        var feeSel = Keccak256.GetFunctionSelector("fee()");
        rpc.EthCallAsync(LiquidityPoolNetwork.Optimism, PoolAddress, Arg.Is<string>(d => d.StartsWith(feeSel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeUint24(poolFee));

        var provider = new VelodromeSlipstreamPoolProvider(rpc, NullLogger<VelodromeSlipstreamPoolProvider>.Instance);
        var raw = await provider.FetchRawPositionAsync(LiquidityPoolNetwork.Optimism, "888");

        Assert.That(provider.Protocol, Is.EqualTo(LiquidityPoolProtocol.VelodromeSlipstream));
        Assert.That(raw, Is.Not.Null);
        Assert.That(raw!.FeeTierBps, Is.EqualTo((int)poolFee));
        Assert.That(raw.UncollectedFees0Raw, Is.EqualTo(new BigInteger(4_000_000_500L)));
        Assert.That(raw.UncollectedFees1Raw, Is.EqualTo(new BigInteger(4_000_001_000L)));
    }

    [Test]
    public async Task Slipstream_FetchRawPositionAsync_ReturnsNullWhenPoolAddressIsZero()
    {
        var rpc = Substitute.For<IEvmJsonRpcClient>();
        var contracts = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Base);
        var q128 = BigInteger.One << 128;

        var posResponse = AbiEncoder.ConcatWords(
            AbiEncoder.EncodeUint256(0),
            AbiEncoder.EncodeAddress(PoolAddress),
            AbiEncoder.EncodeAddress(Token0),
            AbiEncoder.EncodeAddress(Token1),
            AbiEncoder.EncodeInt24(100),
            AbiEncoder.EncodeInt24(60000),
            AbiEncoder.EncodeInt24(70000),
            AbiEncoder.EncodeUint256(1_000_000),
            AbiEncoder.EncodeUint256(10 * q128),
            AbiEncoder.EncodeUint256(20 * q128),
            AbiEncoder.EncodeUint256(0),
            AbiEncoder.EncodeUint256(0));

        rpc.EthCallAsync(LiquidityPoolNetwork.Base, contracts.NonfungiblePositionManager, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(posResponse);
        rpc.EthCallAsync(LiquidityPoolNetwork.Base, contracts.Factory, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeAddress("0x0000000000000000000000000000000000000000"));

        var provider = new AerodromeSlipstreamPoolProvider(rpc, NullLogger<AerodromeSlipstreamPoolProvider>.Instance);
        var raw = await provider.FetchRawPositionAsync(LiquidityPoolNetwork.Base, "123");

        Assert.That(raw, Is.Null);
    }

    private static void SetupStandardPoolCalls(
        IEvmJsonRpcClient rpc,
        LiquidityPoolNetwork network,
        V3ProtocolContracts contracts,
        byte[] word4Bytes,
        string getPoolSig)
    {
        var q128 = BigInteger.One << 128;
        var liquidity = new BigInteger(2_000_000_000L);
        var sqrtPriceX96 = ConcentratedLiquidityMath.GetSqrtRatioAtTick(66000);

        var posResponse = AbiEncoder.ConcatWords(
            AbiEncoder.EncodeUint256(0),
            AbiEncoder.EncodeAddress(PoolAddress),
            AbiEncoder.EncodeAddress(Token0),
            AbiEncoder.EncodeAddress(Token1),
            word4Bytes,
            AbiEncoder.EncodeInt24(60000),
            AbiEncoder.EncodeInt24(70000),
            AbiEncoder.EncodeUint256(liquidity),
            AbiEncoder.EncodeUint256(10 * q128),
            AbiEncoder.EncodeUint256(20 * q128),
            AbiEncoder.EncodeUint256(500),
            AbiEncoder.EncodeUint256(1000));

        rpc.EthCallAsync(network, contracts.NonfungiblePositionManager, Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(posResponse);

        var getPoolSel = Keccak256.GetFunctionSelector(getPoolSig);
        rpc.EthCallAsync(network, contracts.Factory, Arg.Is<string>(d => d.StartsWith(getPoolSel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeAddress(PoolAddress));

        var slot0Sel = Keccak256.GetFunctionSelector("slot0()");
        var fg0Sel = Keccak256.GetFunctionSelector("feeGrowthGlobal0X128()");
        var fg1Sel = Keccak256.GetFunctionSelector("feeGrowthGlobal1X128()");

        rpc.EthCallAsync(network, PoolAddress, Arg.Is<string>(d => d.StartsWith(slot0Sel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(AbiEncoder.EncodeUint256(sqrtPriceX96), AbiEncoder.EncodeInt24(66000)));
        rpc.EthCallAsync(network, PoolAddress, Arg.Is<string>(d => d.StartsWith(fg0Sel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeUint256(15 * q128));
        rpc.EthCallAsync(network, PoolAddress, Arg.Is<string>(d => d.StartsWith(fg1Sel)), null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.EncodeUint256(25 * q128));

        var tickLowerCall = AbiEncoder.EncodeCall("ticks(int24)", AbiEncoder.EncodeInt24(60000));
        var tickUpperCall = AbiEncoder.EncodeCall("ticks(int24)", AbiEncoder.EncodeInt24(70000));

        rpc.EthCallAsync(network, PoolAddress, tickLowerCall, null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(
                AbiEncoder.EncodeUint256(0), AbiEncoder.EncodeUint256(0),
                AbiEncoder.EncodeUint256(2 * q128), AbiEncoder.EncodeUint256(2 * q128)));

        rpc.EthCallAsync(network, PoolAddress, tickUpperCall, null, Arg.Any<CancellationToken>())
            .Returns(AbiEncoder.ConcatWords(
                AbiEncoder.EncodeUint256(0), AbiEncoder.EncodeUint256(0),
                AbiEncoder.EncodeUint256(1 * q128), AbiEncoder.EncodeUint256(1 * q128)));
    }
}
