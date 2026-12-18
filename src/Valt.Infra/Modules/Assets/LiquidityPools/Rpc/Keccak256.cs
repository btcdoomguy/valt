using System.Text;

namespace Valt.Infra.Modules.Assets.LiquidityPools.Rpc;

/// <summary>
/// Pure C# Ethereum Keccak-256 (original Keccak padding 0x01, NOT NIST SHA3-256 0x06).
/// Used for Solidity function selectors and Uniswap V4 PoolId hashing.
/// </summary>
internal static class Keccak256
{
    private const int RateBytes = 136; // (1600 - 2 * 256) / 8

    private static readonly ulong[] RoundConstants =
    [
        0x0000000000000001UL, 0x0000000000008082UL, 0x800000000000808aUL, 0x8000000080008000UL,
        0x000000000000808bUL, 0x0000000080000001UL, 0x8000000080008081UL, 0x8000000000008009UL,
        0x000000000000008aUL, 0x0000000000000088UL, 0x0000000080008009UL, 0x000000008000000aUL,
        0x000000008000808bUL, 0x800000000000008bUL, 0x8000000000008089UL, 0x8000000000008003UL,
        0x8000000000008002UL, 0x8000000000000080UL, 0x000000000000800aUL, 0x800000008000000aUL,
        0x8000000080008081UL, 0x8000000000008080UL, 0x0000000080000001UL, 0x8000000080008008UL
    ];

    private static readonly int[] RotationOffsets =
    [
        0, 1, 62, 28, 27,
        36, 44, 6, 55, 20,
        3, 10, 43, 25, 39,
        41, 45, 15, 21, 8,
        18, 2, 61, 56, 14
    ];

    public static byte[] ComputeHash(string utf8Text) => ComputeHash(Encoding.UTF8.GetBytes(utf8Text));

    public static byte[] ComputeHash(ReadOnlySpan<byte> input)
    {
        var state = new ulong[25];
        var offset = 0;

        // Absorb full blocks
        while (offset + RateBytes <= input.Length)
        {
            XorBlock(state, input.Slice(offset, RateBytes));
            Permute(state);
            offset += RateBytes;
        }

        // Pad final block with Keccak domain separator 0x01 ... 0x80
        Span<byte> finalBlock = stackalloc byte[RateBytes];
        finalBlock.Clear();
        var remaining = input.Length - offset;
        if (remaining > 0)
            input.Slice(offset, remaining).CopyTo(finalBlock);

        finalBlock[remaining] ^= 0x01;
        finalBlock[RateBytes - 1] ^= 0x80;

        XorBlock(state, finalBlock);
        Permute(state);

        // Squeeze 32 bytes (4 little-endian ulongs)
        var output = new byte[32];
        for (var i = 0; i < 4; i++)
        {
            var lane = state[i];
            for (var b = 0; b < 8; b++)
                output[i * 8 + b] = (byte)(lane >> (8 * b));
        }
        return output;
    }

    public static string ComputeHashHex(ReadOnlySpan<byte> input) => Convert.ToHexStringLower(ComputeHash(input));

    public static string ComputeHashHex(string utf8Text) => Convert.ToHexStringLower(ComputeHash(utf8Text));

    public static string GetFunctionSelector(string signature)
    {
        var hash = ComputeHash(signature);
        return "0x" + Convert.ToHexStringLower(hash.AsSpan(0, 4));
    }

    private static void XorBlock(ulong[] state, ReadOnlySpan<byte> block)
    {
        for (var i = 0; i < RateBytes / 8; i++)
        {
            ulong lane = 0;
            for (var b = 0; b < 8; b++)
                lane |= (ulong)block[i * 8 + b] << (8 * b);
            state[i] ^= lane;
        }
    }

    private static void Permute(ulong[] a)
    {
        Span<ulong> c = stackalloc ulong[5];
        Span<ulong> d = stackalloc ulong[5];
        Span<ulong> b = stackalloc ulong[25];

        for (var round = 0; round < 24; round++)
        {
            // Theta
            for (var x = 0; x < 5; x++)
                c[x] = a[x] ^ a[x + 5] ^ a[x + 10] ^ a[x + 15] ^ a[x + 20];

            for (var x = 0; x < 5; x++)
                d[x] = c[(x + 4) % 5] ^ RotateLeft(c[(x + 1) % 5], 1);

            for (var x = 0; x < 5; x++)
                for (var y = 0; y < 5; y++)
                    a[x + 5 * y] ^= d[x];

            // Rho and Pi
            for (var x = 0; x < 5; x++)
            {
                for (var y = 0; y < 5; y++)
                {
                    var idx = x + 5 * y;
                    b[y + 5 * ((2 * x + 3 * y) % 5)] = RotateLeft(a[idx], RotationOffsets[idx]);
                }
            }

            // Chi
            for (var x = 0; x < 5; x++)
                for (var y = 0; y < 5; y++)
                    a[x + 5 * y] = b[x + 5 * y] ^ (~b[(x + 1) % 5 + 5 * y] & b[(x + 2) % 5 + 5 * y]);

            // Iota
            a[0] ^= RoundConstants[round];
        }
    }

    private static ulong RotateLeft(ulong value, int shift) =>
        shift == 0 ? value : (value << shift) | (value >> (64 - shift));
}
