using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace MremoteLP.Core.Import.MremoteNg;

/// <summary>
/// Déchiffrement des valeurs d'un fichier confCons.xml selon les attributs de la racine.
/// Aucun mot de passe en clair n'est conservé au-delà de l'appel : les tampons sont effacés.
/// </summary>
internal sealed class MremoteNgCrypto
{
    public const string DefaultPassword = "mR3m";
    private const int SaltSize = 16;
    private const int NonceSize = 16;
    private const int TagSize = 16;

    private readonly bool _legacy;
    private readonly int _iterations;
    private readonly byte[] _passwordBytes;

    private MremoteNgCrypto(bool legacy, int iterations, string password)
    {
        _legacy = legacy;
        _iterations = iterations;
        _passwordBytes = EncodePassword(password, legacy);
    }

    public static MremoteNgCrypto Create(XElement root, ImportOptions options)
    {
        var engine = (string?)root.Attribute("EncryptionEngine");
        var mode = (string?)root.Attribute("BlockCipherMode");
        var legacy = string.IsNullOrWhiteSpace(engine);
        var iterations = 1000;
        if (!legacy)
        {
            if (!engine!.Equals("AES", StringComparison.OrdinalIgnoreCase))
            {
                throw new ImportFormatException($"Moteur de chiffrement mRemoteNG non pris en charge : {engine}.");
            }

            if (!string.IsNullOrWhiteSpace(mode) && !mode.Equals("GCM", StringComparison.OrdinalIgnoreCase))
            {
                throw new ImportFormatException($"Mode de chiffrement mRemoteNG non pris en charge : {mode}.");
            }

            if (int.TryParse((string?)root.Attribute("KdfIterations"), out var kdf) && kdf > 0)
            {
                iterations = kdf;
            }
        }

        var protectedMarker = (string?)root.Attribute("Protected");
        var password = DefaultPassword;
        if (!string.IsNullOrEmpty(protectedMarker))
        {
            password = ResolvePassword(legacy, iterations, protectedMarker, options);
        }

        return new MremoteNgCrypto(legacy, iterations, password);
    }

    public static bool IsFullFileEncryption(XElement root) =>
        string.Equals((string?)root.Attribute("FullFileEncryption"), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Déchiffre une valeur base64 en octets UTF-8 (l'appelant doit effacer le résultat).</summary>
    public byte[] DecryptBytes(string base64) => Decrypt(_legacy, _iterations, _passwordBytes, base64);

    public string DecryptToString(string base64)
    {
        var bytes = DecryptBytes(base64);
        try
        {
            return Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static string ResolvePassword(bool legacy, int iterations, string protectedMarker, ImportOptions options)
    {
        if (Matches(legacy, iterations, DefaultPassword, protectedMarker, "ThisIsNotProtected"))
        {
            return DefaultPassword;
        }

        if (options.FilePassword is null)
        {
            throw new ImportPasswordRequiredException(false);
        }

        if (!Matches(legacy, iterations, options.FilePassword, protectedMarker, "ThisIsProtected"))
        {
            throw new ImportPasswordRequiredException(true);
        }

        return options.FilePassword;
    }

    private static bool Matches(bool legacy, int iterations, string password, string marker, string expected)
    {
        var pw = EncodePassword(password, legacy);
        try
        {
            var plain = Decrypt(legacy, iterations, pw, marker);
            try
            {
                return Encoding.UTF8.GetString(plain) == expected;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plain);
            }
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException)
        {
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pw);
        }
    }

    // GCM : un octet par caractère (cast (byte)char de mRemoteNG) ; legacy : MD5 de l'UTF-8.
    private static byte[] EncodePassword(string password, bool legacy)
    {
        if (legacy)
        {
            return Encoding.UTF8.GetBytes(password);
        }

        var bytes = new byte[password.Length];
        for (var i = 0; i < password.Length; i++)
        {
            bytes[i] = (byte)password[i];
        }

        return bytes;
    }

    private static byte[] Decrypt(bool legacy, int iterations, byte[] passwordBytes, string base64)
    {
        var data = Convert.FromBase64String(base64.Trim());
        return legacy ? DecryptCbc(passwordBytes, data) : DecryptGcm(passwordBytes, iterations, data);
    }

    private static byte[] DecryptGcm(byte[] passwordBytes, int iterations, byte[] data)
    {
        if (data.Length < SaltSize + NonceSize + TagSize)
        {
            throw new CryptographicException("Données chiffrées trop courtes.");
        }

        var salt = data.AsSpan(0, SaltSize);
        var nonce = data.AsSpan(SaltSize, NonceSize);
        var cipherAndTag = data.AsSpan(SaltSize + NonceSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, iterations, HashAlgorithmName.SHA1, 32);
        try
        {
            return AesGcmAnyNonce.Decrypt(key, nonce, cipherAndTag, salt);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static byte[] DecryptCbc(byte[] passwordBytes, byte[] data)
    {
        if (data.Length < 32 || data.Length % 16 != 0)
        {
            throw new CryptographicException("Données chiffrées invalides.");
        }

        var key = MD5.HashData(passwordBytes);
        try
        {
            using var aes = Aes.Create();
            aes.Key = key;
            return aes.DecryptCbc(data.AsSpan(16), data.AsSpan(0, 16), PaddingMode.PKCS7);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
