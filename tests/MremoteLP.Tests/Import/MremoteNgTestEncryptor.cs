using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MremoteLP.Core.Import.MremoteNg;

namespace MremoteLP.Tests.Import;

/// <summary>Chiffre les placeholders {{ENC:texte}} des templates confCons.</summary>
public static partial class MremoteNgTestEncryptor
{
    public static string ExpandGcm(string template, string password, int iterations = 1000) =>
        Expand(template, text => EncryptGcm(text, password, iterations));

    public static string ExpandLegacy(string template, string password) =>
        Expand(template, text => EncryptCbc(text, password));

    public static string EncryptGcm(string plaintext, string password, int iterations)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(16);
        var pwBytes = password.Select(c => (byte)c).ToArray();
        var key = Rfc2898DeriveBytes.Pbkdf2(pwBytes, salt, iterations, HashAlgorithmName.SHA1, 32);
        var cipher = AesGcmAnyNonce.Encrypt(key, nonce, Encoding.UTF8.GetBytes(plaintext), salt);
        return Convert.ToBase64String([.. salt, .. nonce, .. cipher]);
    }

    // Chiffrement indépendant de MremoteNgCrypto : System.Security.Cryptography.Aes en CBC, clé MD5, IV en tête.
    public static string EncryptCbc(string plaintext, string password)
    {
        var key = MD5.HashData(Encoding.UTF8.GetBytes(password));
        var iv = RandomNumberGenerator.GetBytes(16);
        using var aes = Aes.Create();
        aes.Key = key;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        var cipher = aes.EncryptCbc(Encoding.UTF8.GetBytes(plaintext), iv, PaddingMode.PKCS7);
        return Convert.ToBase64String([.. iv, .. cipher]);
    }

    private static string Expand(string template, Func<string, string> encrypt) =>
        PlaceholderRegex().Replace(template, m => encrypt(m.Groups[1].Value));

    [GeneratedRegex(@"\{\{ENC:(.*?)\}\}")]
    private static partial Regex PlaceholderRegex();
}
