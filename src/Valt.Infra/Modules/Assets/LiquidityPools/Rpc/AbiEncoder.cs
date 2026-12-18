using System.Numerics;
using System.Text;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

internal static class AbiEncoder
{
    public static byte[] EncodeUint256(BigInteger value)
    {
        if (value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), "uint256 cannot be negative");

        var word = new byte[32];
        var bytes = value.ToByteArray(isUnsigned: true, isBigEndian: true);
        if (bytes.Length > 32)
            throw new ArgumentOutOfRangeException(nameof(value), "Value exceeds 256 bits");

        Buffer.BlockCopy(bytes, 0, word, 32 - bytes.Length, bytes.Length);
        return word;
    }

    public static byte[] EncodeUint24(uint value) => EncodeUint256(new BigInteger(value));

    public static byte[] EncodeInt24(int value)
    {
        var word = new byte[32];
        if (value < 0)
            Array.Fill(word, (byte)0xFF);

        var big = new BigInteger(value);
        var bytes = big.ToByteArray(isUnsigned: false, isBigEndian: true);
        Buffer.BlockCopy(bytes, 0, word, 32 - bytes.Length, bytes.Length);
        return word;
    }

    public static byte[] EncodeAddress(string address)
    {
        var hex = StripHexPrefix(address);
        if (hex.Length != 40)
            throw new ArgumentException($"Invalid EVM address: {address}", nameof(address));

        var raw = Convert.FromHexString(hex);
        var word = new byte[32];
        Buffer.BlockCopy(raw, 0, word, 12, 20);
        return word;
    }

    public static byte[] EncodeBytes32(byte[] bytes32)
    {
        if (bytes32.Length != 32)
            throw new ArgumentException("bytes32 must be exactly 32 bytes", nameof(bytes32));

        var word = new byte[32];
        Buffer.BlockCopy(bytes32, 0, word, 0, 32);
        return word;
    }

    public static byte[] ConcatWords(params byte[][] words)
    {
        var result = new byte[words.Length * 32];
        for (var i = 0; i < words.Length; i++)
            Buffer.BlockCopy(words[i], 0, result, i * 32, 32);
        return result;
    }

    public static string EncodeCall(string functionSignature, params byte[][] words)
    {
        var selector = Keccak256.GetFunctionSelector(functionSignature);
        if (words.Length == 0)
            return selector;

        var sb = new StringBuilder(selector.Length + words.Length * 64);
        sb.Append(selector);
        foreach (var word in words)
            sb.Append(Convert.ToHexStringLower(word));
        return sb.ToString();
    }

    public static string StripHexPrefix(string hex) =>
        hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? hex[2..] : hex;
}
