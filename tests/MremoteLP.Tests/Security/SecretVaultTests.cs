using System.Security.Cryptography;
using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Security;
using MremoteLP.Tests.Support;

namespace MremoteLP.Tests.Security;

public class SecretVaultTests
{
    [Fact]
    public async Task DefaultMode_RoundTrip()
    {
        using var fx = await StoreFixture.CreateAsync();
        using var vault = fx.NewVault();
        await vault.InitializeAsync();

        var enc = vault.Protect("P@ss wörd");
        using var back = vault.Unprotect(enc);

        Assert.True(vault.IsUnlocked);
        Assert.Equal("Protection par défaut", vault.StatusLabel);
        Assert.StartsWith("enc:v1:", enc);
        Assert.Equal("P@ss wörd", back!.Reveal());
        Assert.Null(vault.Unprotect(null));
        Assert.Null(vault.Unprotect(""));
    }

    [Fact]
    public void NewHeader_UsesPbkdf2Sha256_600000()
    {
        var header = SecurityHeader.CreateDefault();
        Assert.Equal(600_000, header.Iterations);
        Assert.Equal("AES-256-GCM", header.Algorithm);
        Assert.Equal("PBKDF2-HMAC-SHA256", header.Kdf);
        Assert.Equal(16, Convert.FromBase64String(header.Salt).Length);

        var salt = Convert.FromBase64String(header.Salt);
        var key = SecretCrypto.DeriveKey("secret", salt, header.Iterations);
        var expected = Rfc2898DeriveBytes.Pbkdf2("secret", salt, 600_000, HashAlgorithmName.SHA256, 32);
        Assert.Equal(expected, key);

        var plain = new byte[] { 1, 2, 3, 4, 5 };
        var blob = Convert.FromBase64String(SecretCrypto.Encrypt(key, plain)["enc:v1:".Length..]);
        Assert.Equal(12 + plain.Length + 16, blob.Length);
        var decrypted = new byte[plain.Length];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(blob.AsSpan(0, 12), blob.AsSpan(12, plain.Length), blob.AsSpan(12 + plain.Length, 16), decrypted);
        Assert.Equal(plain, decrypted);
    }

    [Fact]
    public async Task EachSecret_HasUniqueNonce_AndEncV1Prefix()
    {
        using var fx = await StoreFixture.CreateAsync();
        using var vault = fx.NewVault();
        await vault.InitializeAsync();

        var values = Enumerable.Range(0, 40).Select(_ => vault.Protect("même secret")).ToList();
        var nonces = values.Select(v => Convert.ToHexString(Convert.FromBase64String(v["enc:v1:".Length..]).AsSpan(0, 12))).ToHashSet();

        Assert.All(values, v => Assert.StartsWith("enc:v1:", v));
        Assert.Equal(values.Count, values.Distinct().Count());
        Assert.Equal(values.Count, nonces.Count);
    }

    [Fact]
    public async Task MasterMode_WrongPassword_Rejected()
    {
        using var fx = await StoreFixture.CreateAsync();
        using (var first = fx.NewVault())
        {
            await first.InitializeAsync();
            Assert.Equal(SaveResult.Saved, await first.EnableMasterAsync("bon-mdp".AsMemory(), false));
        }

        using var vault = fx.NewVault();
        await vault.InitializeAsync();
        Assert.False(vault.IsUnlocked);
        Assert.False(await vault.UnlockAsync("mauvais".AsMemory(), false));
        Assert.False(vault.IsUnlocked);
        Assert.True(await vault.UnlockAsync("bon-mdp".AsMemory(), false));
        Assert.True(vault.IsUnlocked);
        Assert.Equal("Mot de passe maître actif", vault.StatusLabel);
    }

    [Fact]
    public async Task MasterMode_Locked_SettingsReadable_SecretsThrowLocked()
    {
        using var fx = await StoreFixture.CreateAsync();
        using (var first = fx.NewVault())
        {
            await first.InitializeAsync();
            TestDocuments.SeedSecrets(fx.Store.Document, first);
            await fx.Store.SaveAsync();
            await first.EnableMasterAsync("bon-mdp".AsMemory(), false);
        }

        using var vault = fx.NewVault();
        await vault.InitializeAsync();

        Assert.Equal("Mot de passe maître actif (verrouillé)", vault.StatusLabel);
        var web = fx.Store.Document.FindSession(TestDocuments.WebId)!;
        Assert.Equal("10.0.0.5", web.Host);
        Assert.Equal(SshAuthMethod.PrivateKey, web.Settings.SshAuthMethod);
        Assert.Throws<SecretsLockedException>(() => vault.Unprotect(web.Settings.PrivateKeyPassphraseEnc));
        Assert.Throws<SecretsLockedException>(() => vault.Protect("x"));
    }

    [Fact]
    public async Task RememberOnThisMachine_UnlocksWithoutPassword()
    {
        using var fx = await StoreFixture.CreateAsync();
        using (var first = fx.NewVault())
        {
            await first.InitializeAsync();
            Assert.Equal(SaveResult.Saved, await first.EnableMasterAsync("bon-mdp".AsMemory(), true));
            Assert.True(first.IsRememberedOnThisMachine);
        }

        using var vault = fx.NewVault();
        await vault.InitializeAsync();
        Assert.True(vault.IsUnlocked);
        Assert.True(vault.IsRememberedOnThisMachine);

        vault.ForgetOnThisMachine();
        using var after = fx.NewVault();
        await after.InitializeAsync();
        Assert.False(after.IsUnlocked);
    }
}
