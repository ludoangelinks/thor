using System.Buffers.Binary;
using System.Security.Cryptography;

namespace MremoteLP.Core.Import.MremoteNg;

/// <summary>
/// AES-GCM logiciel acceptant un IV de longueur quelconque (NIST SP 800-38D).
/// .NET AesGcm n'accepte que 12 octets ; mRemoteNG (BouncyCastle) utilise 16 octets.
/// Sortie : ciphertext | tag (16 octets).
/// </summary>
public static class AesGcmAnyNonce
{
    private const int BlockSize = 16;
    private const int TagSize = 16;

    public static byte[] Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> aad)
    {
        if (nonce.IsEmpty)
        {
            throw new ArgumentException("Le nonce ne peut pas être vide.", nameof(nonce));
        }

        using var aes = CreateAes(key);
        var (h, j0) = Setup(aes, nonce);
        var result = new byte[plaintext.Length + TagSize];
        Ctr(aes, j0, plaintext, result.AsSpan(0, plaintext.Length));
        ComputeTag(aes, h, j0, aad, result.AsSpan(0, plaintext.Length), result.AsSpan(plaintext.Length));
        return result;
    }

    public static byte[] Decrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertextAndTag, ReadOnlySpan<byte> aad)
    {
        if (nonce.IsEmpty)
        {
            throw new ArgumentException("Le nonce ne peut pas être vide.", nameof(nonce));
        }

        if (ciphertextAndTag.Length < TagSize)
        {
            throw new CryptographicException("Données chiffrées trop courtes.");
        }

        var ct = ciphertextAndTag[..^TagSize];
        var tag = ciphertextAndTag[^TagSize..];
        using var aes = CreateAes(key);
        var (h, j0) = Setup(aes, nonce);
        Span<byte> expected = stackalloc byte[TagSize];
        ComputeTag(aes, h, j0, aad, ct, expected);
        if (!CryptographicOperations.FixedTimeEquals(expected, tag))
        {
            throw new CryptographicException("Le tag d'authentification est invalide.");
        }

        var plain = new byte[ct.Length];
        Ctr(aes, j0, ct, plain);
        return plain;
    }

    private static Aes CreateAes(ReadOnlySpan<byte> key)
    {
        var aes = Aes.Create();
        aes.Key = key.ToArray();
        return aes;
    }

    private static (UInt128 H, byte[] J0) Setup(Aes aes, ReadOnlySpan<byte> nonce)
    {
        Span<byte> zero = stackalloc byte[BlockSize];
        Span<byte> hBlock = stackalloc byte[BlockSize];
        zero.Clear();
        aes.EncryptEcb(zero, hBlock, PaddingMode.None);
        var h = Load(hBlock);

        var j0 = new byte[BlockSize];
        if (nonce.Length == 12)
        {
            nonce.CopyTo(j0);
            j0[15] = 1;
        }
        else
        {
            var y = GhashUpdate(UInt128.Zero, h, nonce);
            Span<byte> lenBlock = stackalloc byte[BlockSize];
            lenBlock.Clear();
            BinaryPrimitives.WriteUInt64BigEndian(lenBlock[8..], (ulong)nonce.Length * 8);
            y = Mul(y ^ Load(lenBlock), h);
            Store(y, j0);
        }

        return (h, j0);
    }

    private static void ComputeTag(Aes aes, UInt128 h, byte[] j0, ReadOnlySpan<byte> aad, ReadOnlySpan<byte> ciphertext, Span<byte> tag)
    {
        var y = GhashUpdate(UInt128.Zero, h, aad);
        y = GhashUpdate(y, h, ciphertext);
        Span<byte> lenBlock = stackalloc byte[BlockSize];
        BinaryPrimitives.WriteUInt64BigEndian(lenBlock, (ulong)aad.Length * 8);
        BinaryPrimitives.WriteUInt64BigEndian(lenBlock[8..], (ulong)ciphertext.Length * 8);
        y = Mul(y ^ Load(lenBlock), h);

        Span<byte> s = stackalloc byte[BlockSize];
        Store(y, s);
        Span<byte> ek = stackalloc byte[BlockSize];
        aes.EncryptEcb(j0, ek, PaddingMode.None);
        for (var i = 0; i < TagSize; i++)
        {
            tag[i] = (byte)(s[i] ^ ek[i]);
        }
    }

    // GHASH sur data complétée de zéros jusqu'à un multiple de 16.
    private static UInt128 GhashUpdate(UInt128 y, UInt128 h, ReadOnlySpan<byte> data)
    {
        Span<byte> block = stackalloc byte[BlockSize];
        for (var offset = 0; offset < data.Length; offset += BlockSize)
        {
            var n = Math.Min(BlockSize, data.Length - offset);
            block.Clear();
            data.Slice(offset, n).CopyTo(block);
            y = Mul(y ^ Load(block), h);
        }

        return y;
    }

    // CTR avec incrément 32 bits ; premier bloc de keystream = inc32(J0).
    private static void Ctr(Aes aes, byte[] j0, ReadOnlySpan<byte> input, Span<byte> output)
    {
        Span<byte> counter = stackalloc byte[BlockSize];
        Span<byte> stream = stackalloc byte[BlockSize];
        j0.CopyTo(counter);
        for (var offset = 0; offset < input.Length; offset += BlockSize)
        {
            var c = BinaryPrimitives.ReadUInt32BigEndian(counter[12..]) + 1;
            BinaryPrimitives.WriteUInt32BigEndian(counter[12..], c);
            aes.EncryptEcb(counter, stream, PaddingMode.None);
            var n = Math.Min(BlockSize, input.Length - offset);
            for (var i = 0; i < n; i++)
            {
                output[offset + i] = (byte)(input[offset + i] ^ stream[i]);
            }
        }

        CryptographicOperations.ZeroMemory(stream);
    }

    private static UInt128 Load(ReadOnlySpan<byte> block) => BinaryPrimitives.ReadUInt128BigEndian(block);

    private static void Store(UInt128 value, Span<byte> block) => BinaryPrimitives.WriteUInt128BigEndian(block, value);

    // Multiplication dans GF(2^128) (algorithme 1 de SP 800-38D, bit 0 = bit de poids fort).
    private static UInt128 Mul(UInt128 x, UInt128 y)
    {
        var z = UInt128.Zero;
        var v = y;
        var r = new UInt128(0xE100000000000000UL, 0);
        for (var i = 127; i >= 0; i--)
        {
            if (((x >> i) & UInt128.One) != UInt128.Zero)
            {
                z ^= v;
            }

            var lsb = (v & UInt128.One) != UInt128.Zero;
            v >>= 1;
            if (lsb)
            {
                v ^= r;
            }
        }

        return z;
    }
}
