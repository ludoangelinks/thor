using System.Security.Cryptography;

namespace MremoteLP.Core.Security;

/// <summary>AES-256-GCM, clé PBKDF2-HMAC-SHA256, format enc:v1:base64(nonce12|ciphertext|tag16).</summary>
public static class SecretCrypto
{
    public const int SaltSize = 16;
    public const int KeySize = 32;
    public const int NonceSize = 12;
    public const int TagSize = 16;

    /// <summary>Valeur intégrée dont dérive la clé du mode « default » (obfuscation, pas une protection forte).</summary>
    internal const string DefaultPassphrase = "MremoteLP/default-protection/v1/6b1f0c4e";

    internal const string VerifierConstant = "MremoteLP-verifier-v1";

    public static byte[] DeriveKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, KeySize);

    public static string Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> plaintext)
    {
        var blob = new byte[NonceSize + plaintext.Length + TagSize];
        var nonce = blob.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, blob.AsSpan(NonceSize, plaintext.Length), blob.AsSpan(NonceSize + plaintext.Length, TagSize));
        return SecretFormat.Prefix + Convert.ToBase64String(blob);
    }

    /// <summary>Déchiffre ; CryptographicException si format invalide, clé erronée ou donnée altérée. L'appelant efface le résultat.</summary>
    public static byte[] Decrypt(ReadOnlySpan<byte> key, string protectedValue)
    {
        if (!SecretFormat.IsProtected(protectedValue))
        {
            throw new CryptographicException("Valeur secrète au format inattendu.");
        }

        byte[] blob;
        try
        {
            blob = Convert.FromBase64String(protectedValue[SecretFormat.Prefix.Length..]);
        }
        catch (FormatException ex)
        {
            throw new CryptographicException("Valeur secrète illisible.", ex);
        }

        if (blob.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("Valeur secrète tronquée.");
        }

        var cipherLength = blob.Length - NonceSize - TagSize;
        var plaintext = new byte[cipherLength];
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(
                blob.AsSpan(0, NonceSize),
                blob.AsSpan(NonceSize, cipherLength),
                blob.AsSpan(NonceSize + cipherLength, TagSize),
                plaintext);
            return plaintext;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(plaintext);
            throw;
        }
    }

    internal static string CreateVerifier(ReadOnlySpan<byte> key) =>
        Encrypt(key, System.Text.Encoding.UTF8.GetBytes(VerifierConstant));

    internal static bool VerifyVerifier(ReadOnlySpan<byte> key, string? verifier)
    {
        if (string.IsNullOrEmpty(verifier))
        {
            return false;
        }

        byte[]? plain = null;
        try
        {
            plain = Decrypt(key, verifier);
            return CryptographicOperations.FixedTimeEquals(plain, System.Text.Encoding.UTF8.GetBytes(VerifierConstant));
        }
        catch (CryptographicException)
        {
            return false;
        }
        finally
        {
            if (plain is not null)
            {
                CryptographicOperations.ZeroMemory(plain);
            }
        }
    }

    /// <summary>Re-chiffre une valeur enc:v1 de l'ancienne clé vers la nouvelle ; les valeurs non protégées sont inchangées.</summary>
    internal static string? Reencrypt(string? value, byte[] oldKey, byte[] newKey)
    {
        if (!SecretFormat.IsProtected(value))
        {
            return value;
        }

        var plain = Decrypt(oldKey, value!);
        try
        {
            return Encrypt(newKey, plain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }
}
