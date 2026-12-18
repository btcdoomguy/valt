using System.Numerics;
using System.Text;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

internal static class AbiDecoder
{
    public static byte[] FromHex(string hex)
    {
        var clean = AbiEncoder.StripHexPrefix(hex);
        if (clean.Length == 0)
            return [];
        return Convert.FromHexString(clean);
    }

    public static ReadOnlySpan<byte> GetWord(ReadOnlySpan<byte> data, int wordIndex)
    {
        var offset = wordIndex * 32;
        if (offset + 32 > data.Length)
            throw new InvalidOperationException($"ABI response too short for word {wordIndex} (length={data.Length})");
        return data.Slice(offset, 32);
    }

    public static BigInteger DecodeUint256(ReadOnlySpan<byte> data, int wordIndex) =>
        new BigInteger(GetWord(data, wordIndex), isUnsigned: true, isBigEndian: true);

    public static BigInteger DecodeUint128(ReadOnlySpan<byte> data, int wordIndex) =>
        DecodeUint256(data, wordIndex);

    public static int DecodeUint24(ReadOnlySpan<byte> data, int wordIndex) =>
        (int)DecodeUint256(data, wordIndex);

    public static int DecodeInt24(ReadOnlySpan<byte> data, int wordIndex)
    {
        var word = GetWord(data, wordIndex);
        // Low 3 bytes in big-endian two's complement
        int raw = (word[29] << 16) | (word[30] << 8) | word[31];
        if ((raw & 0x800000) != 0)
            raw |= unchecked((int)0xFF000000);
        return raw;
    }

    public static string DecodeAddress(ReadOnlySpan<byte> data, int wordIndex)
    {
        var word = GetWord(data, wordIndex);
        return "0x" + Convert.ToHexStringLower(word.Slice(12, 20));
    }

    public static byte[] DecodeBytes32(ReadOnlySpan<byte> data, int wordIndex) =>
        GetWord(data, wordIndex).ToArray();

    /// <summary>
    /// Decodes an ERC-20 string return value (supports both dynamic ABI string and fixed bytes32 like MKR).
    /// </summary>
    public static string DecodeString(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0)
            return string.Empty;

        // Fixed bytes32 fallback (32 bytes total)
        if (data.Length == 32)
        {
            var trimmed = data.TrimEnd((byte)0);
            return Encoding.UTF8.GetString(trimmed);
        }

        if (data.Length < 64)
            return string.Empty;

        var offset = (int)DecodeUint256(data, 0);
        if (offset + 32 > data.Length)
            return string.Empty;

        var length = (int)new BigInteger(data.Slice(offset, 32), isUnsigned: true, isBigEndian: true);
        if (length <= 0 || offset + 32 + length > data.Length)
            return string.Empty;

        return Encoding.UTF8.GetString(data.Slice(offset + 32, length)).TrimEnd('\0');
    }
}
