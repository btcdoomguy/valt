using Valt.Core.Modules.Assets;
using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class ChainRegistryTests
{
    [TestCase(LiquidityPoolProtocol.UniswapV3, LiquidityPoolNetwork.Base, true)]
    [TestCase(LiquidityPoolProtocol.UniswapV3, LiquidityPoolNetwork.Ethereum, true)]
    [TestCase(LiquidityPoolProtocol.UniswapV3, LiquidityPoolNetwork.Arbitrum, true)]
    [TestCase(LiquidityPoolProtocol.UniswapV3, LiquidityPoolNetwork.Polygon, true)]
    [TestCase(LiquidityPoolProtocol.UniswapV3, LiquidityPoolNetwork.Optimism, true)]
    [TestCase(LiquidityPoolProtocol.UniswapV4, LiquidityPoolNetwork.Base, true)]
    [TestCase(LiquidityPoolProtocol.UniswapV4, LiquidityPoolNetwork.Ethereum, true)]
    [TestCase(LiquidityPoolProtocol.UniswapV4, LiquidityPoolNetwork.Arbitrum, true)]
    [TestCase(LiquidityPoolProtocol.UniswapV4, LiquidityPoolNetwork.Polygon, false)]
    [TestCase(LiquidityPoolProtocol.UniswapV4, LiquidityPoolNetwork.Optimism, false)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Base, true)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Ethereum, true)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Arbitrum, true)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Polygon, false)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Optimism, false)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Base, true)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Ethereum, true)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Arbitrum, true)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Polygon, true)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Optimism, true)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Base, true)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Ethereum, false)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Arbitrum, false)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Polygon, false)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Optimism, false)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Optimism, true)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Base, false)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Ethereum, false)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Arbitrum, false)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Polygon, false)]
    [TestCase(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.HyperEvm, false)]
    [TestCase(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.HyperEvm, true)]
    [TestCase(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.Base, false)]
    [TestCase(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.Ethereum, false)]
    [TestCase(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.Arbitrum, false)]
    [TestCase(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.Polygon, false)]
    [TestCase(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.Optimism, false)]
    [TestCase(LiquidityPoolProtocol.UniswapV3, LiquidityPoolNetwork.HyperEvm, false)]
    [TestCase(LiquidityPoolProtocol.UniswapV4, LiquidityPoolNetwork.HyperEvm, false)]
    [TestCase(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.HyperEvm, false)]
    [TestCase(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.HyperEvm, false)]
    [TestCase(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.HyperEvm, false)]
    public void IsSupported_EnforcesProtocolNetworkMatrix(
        LiquidityPoolProtocol protocol,
        LiquidityPoolNetwork network,
        bool expected)
    {
        Assert.That(ChainRegistry.IsSupported(protocol, network), Is.EqualTo(expected));
    }

    [Test]
    public void GetSupportedNetworks_ReturnsExpectedNetworksForAllProtocols()
    {
        Assert.That(
            ChainRegistry.GetSupportedNetworks(LiquidityPoolProtocol.UniswapV3),
            Is.EquivalentTo(new[]
            {
                LiquidityPoolNetwork.Base,
                LiquidityPoolNetwork.Ethereum,
                LiquidityPoolNetwork.Arbitrum,
                LiquidityPoolNetwork.Polygon,
                LiquidityPoolNetwork.Optimism
            }));

        Assert.That(
            ChainRegistry.GetSupportedNetworks(LiquidityPoolProtocol.UniswapV4),
            Is.EquivalentTo(new[]
            {
                LiquidityPoolNetwork.Base,
                LiquidityPoolNetwork.Ethereum,
                LiquidityPoolNetwork.Arbitrum
            }));

        Assert.That(
            ChainRegistry.GetSupportedNetworks(LiquidityPoolProtocol.PancakeSwapV3),
            Is.EquivalentTo(new[]
            {
                LiquidityPoolNetwork.Base,
                LiquidityPoolNetwork.Ethereum,
                LiquidityPoolNetwork.Arbitrum
            }));

        Assert.That(
            ChainRegistry.GetSupportedNetworks(LiquidityPoolProtocol.SushiSwapV3),
            Is.EquivalentTo(new[]
            {
                LiquidityPoolNetwork.Base,
                LiquidityPoolNetwork.Ethereum,
                LiquidityPoolNetwork.Arbitrum,
                LiquidityPoolNetwork.Polygon,
                LiquidityPoolNetwork.Optimism
            }));

        Assert.That(
            ChainRegistry.GetSupportedNetworks(LiquidityPoolProtocol.AerodromeSlipstream),
            Is.EquivalentTo(new[] { LiquidityPoolNetwork.Base }));

        Assert.That(
            ChainRegistry.GetSupportedNetworks(LiquidityPoolProtocol.VelodromeSlipstream),
            Is.EquivalentTo(new[] { LiquidityPoolNetwork.Optimism }));

        Assert.That(
            ChainRegistry.GetSupportedNetworks(LiquidityPoolProtocol.HyperSwapV3),
            Is.EquivalentTo(new[] { LiquidityPoolNetwork.HyperEvm }));
    }

    [Test]
    public void GetV3Contracts_ReturnsVerifiedAddressesAndThrowsWhenUnsupported()
    {
        var aero = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Base);
        Assert.That(aero.NonfungiblePositionManager, Is.EqualTo("0x827922686190790b37229fd06084350E74485b72"));
        Assert.That(aero.Factory, Is.EqualTo("0x5e7BB104d84c7CB9B682AaC2F3d509f5F406809A"));

        var velo = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.VelodromeSlipstream, LiquidityPoolNetwork.Optimism);
        Assert.That(velo.NonfungiblePositionManager, Is.EqualTo("0x416b433906b1B72FA758e166e239c43d68dC6F29"));
        Assert.That(velo.Factory, Is.EqualTo("0xCc0bDDB707055e04e497aB22a59c2aF4391cd12F"));

        var sushiArb = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.SushiSwapV3, LiquidityPoolNetwork.Arbitrum);
        Assert.That(sushiArb.NonfungiblePositionManager, Is.EqualTo("0xF0cBce1942A68BEB3d1b73F0dd86C8DCc363eF49"));
        Assert.That(sushiArb.Factory, Is.EqualTo("0x1af415a1EbA07a4986a52B6f2e7dE7003D82231e"));

        var pancakeArb = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Arbitrum);
        Assert.That(pancakeArb.NonfungiblePositionManager, Is.EqualTo("0x427bF5b37357632377eCbEC9de3626C71A5396c1"));
        Assert.That(pancakeArb.Factory, Is.EqualTo("0x0BFbCF9fa4f9C56B0F40a671Ad40E0805A091865"));

        var hyperSwap = ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.HyperEvm);
        Assert.That(hyperSwap.NonfungiblePositionManager, Is.EqualTo("0x6eDA206207c09e5428F281761DdC0D300851fBC8"));
        Assert.That(hyperSwap.Factory, Is.EqualTo("0xB1c0fa0B789320044A6F623cFe5eBda9562602E3"));

        Assert.Throws<NotSupportedException>(() =>
            ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.AerodromeSlipstream, LiquidityPoolNetwork.Optimism));
        Assert.Throws<NotSupportedException>(() =>
            ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.PancakeSwapV3, LiquidityPoolNetwork.Polygon));
        Assert.Throws<NotSupportedException>(() =>
            ChainRegistry.GetV3Contracts(LiquidityPoolProtocol.HyperSwapV3, LiquidityPoolNetwork.Base));
    }

    [Test]
    public void HyperEvm_HasDefaultRpcsAndDefiLlamaSlug()
    {
        var rpcs = ChainRegistry.GetDefaultRpcUrls(LiquidityPoolNetwork.HyperEvm);
        Assert.That(rpcs, Is.EqualTo(new[]
        {
            "https://rpc.hyperliquid.xyz/evm",
            "https://hyperliquid.drpc.org",
            "https://public.1rpc.io/hyperliquid"
        }));

        Assert.That(ChainRegistry.GetDefiLlamaChainSlug(LiquidityPoolNetwork.HyperEvm), Is.EqualTo("hyperliquid-l1"));
    }
}
