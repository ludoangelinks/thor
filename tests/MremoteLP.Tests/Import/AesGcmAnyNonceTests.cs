using System.Security.Cryptography;
using MremoteLP.Core.Import.MremoteNg;

namespace MremoteLP.Tests.Import;

public class AesGcmAnyNonceTests
{
    [Fact]
    public void NistGcmTestCase6_60ByteIv()
    {
        var key = Convert.FromHexString("feffe9928665731c6d6a8f9467308308");
        var iv = Convert.FromHexString("9313225df88406e555909c5aff5269aa6a7a9538534f7da1e4c303d2a318a728c3c0c95156809539fcf0e2429a6b525416aedbf5a0de6a57a637b39b");
        var aad = Convert.FromHexString("feedfacedeadbeeffeedfacedeadbeefabaddad2");
        var plain = Convert.FromHexString("d9313225f88406e5a55909c5aff5269a86a7a9531534f7da2e4c303d8a318a721c3c0c95956809532fcf0e2449a6b525b16aedf5aa0de657ba637b39");
        var expectedCipher = Convert.FromHexString("8ce24998625615b603a033aca13fb894be9112a5c3a211a8ba262a3cca7e2ca701e4a9a4fba43c90ccdcb281d48c7c6fd62875d2aca417034c34aee5");
        var expectedTag = Convert.FromHexString("619cc5aefffe0bfa462af43c1699d050");

        var result = AesGcmAnyNonce.Encrypt(key, iv, plain, aad);

        Assert.Equal(plain.Length + 16, result.Length);
        Assert.Equal(Convert.ToHexString(expectedCipher), Convert.ToHexString(result[..plain.Length]));
        Assert.Equal(Convert.ToHexString(expectedTag), Convert.ToHexString(result[plain.Length..]));
        Assert.Equal(plain, AesGcmAnyNonce.Decrypt(key, iv, result, aad));
    }

    [Fact]
    public void TwelveByteNonce_MatchesDotNetAesGcm()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var aad = RandomNumberGenerator.GetBytes(16);
        var plain = RandomNumberGenerator.GetBytes(37);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using (var gcm = new AesGcm(key, 16))
        {
            gcm.Encrypt(nonce, plain, cipher, tag, aad);
        }

        var result = AesGcmAnyNonce.Encrypt(key, nonce, plain, aad);

        Assert.Equal([.. cipher, .. tag], result);
    }

    [Fact]
    public void RoundTrip_16ByteNonce()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var nonce = RandomNumberGenerator.GetBytes(16);
        var aad = RandomNumberGenerator.GetBytes(16);
        var plain = System.Text.Encoding.UTF8.GetBytes("Mot de passe é€ très secret");

        var encrypted = AesGcmAnyNonce.Encrypt(key, nonce, plain, aad);

        Assert.Equal(plain, AesGcmAnyNonce.Decrypt(key, nonce, encrypted, aad));
    }

    [Fact]
    public void TamperedTag_Throws()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var nonce = RandomNumberGenerator.GetBytes(16);
        var aad = new byte[16];
        var encrypted = AesGcmAnyNonce.Encrypt(key, nonce, [1, 2, 3, 4], aad);
        encrypted[^1] ^= 0x01;

        Assert.Throws<CryptographicException>(() => AesGcmAnyNonce.Decrypt(key, nonce, encrypted, aad));
    }
}
