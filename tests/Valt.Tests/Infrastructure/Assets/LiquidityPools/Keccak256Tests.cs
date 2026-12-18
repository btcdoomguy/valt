using Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

namespace Valt.Tests.Infrastructure.Assets.LiquidityPools;

[TestFixture]
public class Keccak256Tests
{
    [Test]
    public void EmptyInput_MatchesEthereumKeccak256Vector()
    {
        var hex = Keccak256.ComputeHashHex(string.Empty);
        Assert.That(hex, Is.EqualTo("c5d2460186f7233c927e7db2dcc703c0e500b653ca82273b7bfad8045d85a470"));
    }

    [TestCase("positions(uint256)", "0x99fbab88")]
    [TestCase("slot0()", "0x3850c7bd")]
    [TestCase("getPool(address,address,uint24)", "0x1698ee82")]
    [TestCase("symbol()", "0x95d89b41")]
    [TestCase("decimals()", "0x313ce567")]
    [TestCase("feeGrowthGlobal0X128()", "0xf3058399")]
    [TestCase("feeGrowthGlobal1X128()", "0x46141319")]
    [TestCase("ticks(int24)", "0xf30dba93")]
    [TestCase("getPoolAndPositionInfo(uint256)", "0x7ba03aad")]
    [TestCase("getSlot0(bytes32)", "0xc815641c")]
    [TestCase("getFeeGrowthInside(bytes32,int24,int24)", "0x53e9c1fb")]
    public void GetFunctionSelector_MatchesKnownSoliditySelectors(string signature, string expectedSelector)
    {
        Assert.That(Keccak256.GetFunctionSelector(signature), Is.EqualTo(expectedSelector));
    }

    [Test]
    public void AbiEncoderAndDecoder_RoundTripSignedTicksAndAddresses()
    {
        var negTickWord = AbiEncoder.EncodeInt24(-276320);
        Assert.That(AbiDecoder.DecodeInt24(negTickWord, 0), Is.EqualTo(-276320));

        var posTickWord = AbiEncoder.EncodeInt24(112345);
        Assert.That(AbiDecoder.DecodeInt24(posTickWord, 0), Is.EqualTo(112345));

        const string addr = "0xcbb7c0000ab88b473b1f5afd9ef808440eed33bf";
        var addrWord = AbiEncoder.EncodeAddress(addr);
        Assert.That(AbiDecoder.DecodeAddress(addrWord, 0), Is.EqualTo(addr));
    }
}
