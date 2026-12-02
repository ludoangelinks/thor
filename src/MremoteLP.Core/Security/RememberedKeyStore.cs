using System.Security.Cryptography;
using System.Text;
using MremoteLP.Core.Logging;

namespace MremoteLP.Core.Security;

/// <summary>Clé maître mémorisée : fichier DPAPI CurrentUser de [sel 16 | clé 32] (entropie « MremoteLP.v1 »).</summary>
internal static class RememberedKeyStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("MremoteLP.v1");

    public static void Save(string file, ReadOnlySpan<byte> salt, ReadOnlySpan<byte> key)
    {
        var plain = new byte[SecretCrypto.SaltSize + SecretCrypto.KeySize];
        try
        {
            salt.CopyTo(plain);
            key.CopyTo(plain.AsSpan(SecretCrypto.SaltSize));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            var blob = DpapiNative.Protect(plain, Entropy);
            File.WriteAllBytes(file, blob);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    /// <summary>Clé mémorisée pour ce sel, ou null (absente, invalide, autre sel). L'appelant efface la clé.</summary>
    public static byte[]? TryLoad(string file, ReadOnlySpan<byte> salt)
    {
        if (!File.Exists(file))
        {
            return null;
        }

        byte[]? plain = null;
        try
        {
            plain = DpapiNative.Unprotect(File.ReadAllBytes(file), Entropy);
            if (plain.Length != SecretCrypto.SaltSize + SecretCrypto.KeySize
                || !plain.AsSpan(0, SecretCrypto.SaltSize).SequenceEqual(salt))
            {
                return null;
            }

            return plain.AsSpan(SecretCrypto.SaltSize).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            AppLog.Warn("Clé mémorisée inutilisable sur ce poste.", ex);
            return null;
        }
        finally
        {
            if (plain is not null)
            {
                CryptographicOperations.ZeroMemory(plain);
            }
        }
    }

    /// <summary>Mémorise (remember) ou oublie la clé ; retourne l'état final « mémorisée ».</summary>
    public static bool Apply(string file, bool remember, string saltBase64, ReadOnlySpan<byte> key)
    {
        try
        {
            if (!remember)
            {
                Delete(file);
                return false;
            }

            Save(file, Convert.FromBase64String(saltBase64), key);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            AppLog.Warn("Mémorisation de la clé sur ce poste impossible.", ex);
            return false;
        }
    }

    public static void Delete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("Suppression de la clé mémorisée impossible.", ex);
        }
    }
}
