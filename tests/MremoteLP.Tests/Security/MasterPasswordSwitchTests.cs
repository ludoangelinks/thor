using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Security;
using MremoteLP.Tests.Support;

namespace MremoteLP.Tests.Security;

public class MasterPasswordSwitchTests
{
    private static async Task<(SecretVault Vault, Dictionary<string, string> Secrets)> SeededAsync(StoreFixture fx)
    {
        var vault = fx.NewVault();
        await vault.InitializeAsync();
        var secrets = TestDocuments.SeedSecrets(fx.Store.Document, vault);
        await fx.Store.SaveAsync();
        return (vault, secrets);
    }

    [Fact]
    public async Task EnableMaster_ReencryptsAllSecrets_AndBacksUp()
    {
        using var fx = await StoreFixture.CreateAsync();
        var (vault, secrets) = await SeededAsync(fx);
        using var _ = vault;
        var before = TestDocuments.ReadSecrets(fx.Store.Document);
        var oldSalt = fx.Store.Document.Security.Salt;
        var backups = fx.Store.ListBackups().Count;

        var result = await vault.EnableMasterAsync("nouveau-mdp".AsMemory(), false);

        Assert.Equal(SaveResult.Saved, result);
        var security = fx.Store.Document.Security;
        Assert.Equal(ProtectionMode.Master, security.Mode);
        Assert.NotNull(security.Verifier);
        Assert.NotEqual(oldSalt, security.Salt);
        var after = TestDocuments.ReadSecrets(fx.Store.Document);
        Assert.All(after, kv => Assert.NotEqual(before[kv.Key], kv.Value));
        TestDocuments.AssertSecrets(fx.Store.Document, vault, secrets);
        Assert.True(fx.Store.ListBackups().Count > backups);

        var onDisk = File.ReadAllText(fx.SessionsFile);
        Assert.DoesNotContain("profil-é-1", onDisk);
        Assert.Contains("\"mode\": \"master\"", onDisk);
        Assert.False(vault.IsRememberedOnThisMachine);
    }

    [Fact]
    public async Task DisableMaster_ReturnsToDefault()
    {
        using var fx = await StoreFixture.CreateAsync();
        var (vault, secrets) = await SeededAsync(fx);
        using var _ = vault;
        await vault.EnableMasterAsync("mdp".AsMemory(), true);

        var result = await vault.DisableMasterAsync("mdp".AsMemory());

        Assert.Equal(SaveResult.Saved, result);
        Assert.Equal(ProtectionMode.Default, fx.Store.Document.Security.Mode);
        Assert.Null(fx.Store.Document.Security.Verifier);
        Assert.False(vault.IsRememberedOnThisMachine);
        Assert.False(File.Exists(fx.KeyFile));
        TestDocuments.AssertSecrets(fx.Store.Document, vault, secrets);

        using var fresh = fx.NewVault();
        await fresh.InitializeAsync();
        Assert.True(fresh.IsUnlocked);
        TestDocuments.AssertSecrets(fx.Store.Document, fresh, secrets);
    }

    [Fact]
    public async Task ChangeMaster_OldPasswordRejected()
    {
        using var fx = await StoreFixture.CreateAsync();
        var (vault, secrets) = await SeededAsync(fx);
        using var _ = vault;
        await vault.EnableMasterAsync("ancien".AsMemory(), false);

        Assert.Equal(SaveResult.Saved, await vault.ChangeMasterAsync("ancien".AsMemory(), "nouveau".AsMemory(), false));

        using var fresh = fx.NewVault();
        await fresh.InitializeAsync();
        Assert.False(await fresh.UnlockAsync("ancien".AsMemory(), false));
        Assert.True(await fresh.UnlockAsync("nouveau".AsMemory(), false));
        TestDocuments.AssertSecrets(fx.Store.Document, fresh, secrets);
    }

    [Fact]
    public async Task ChangeMaster_WrongCurrent_Throws_FileUnchanged()
    {
        using var fx = await StoreFixture.CreateAsync();
        var (vault, secrets) = await SeededAsync(fx);
        using var _ = vault;
        await vault.EnableMasterAsync("ancien".AsMemory(), false);
        var bytes = File.ReadAllBytes(fx.SessionsFile);
        var backups = fx.Store.ListBackups().Count;

        await Assert.ThrowsAsync<InvalidMasterPasswordException>(() =>
            vault.ChangeMasterAsync("faux".AsMemory(), "nouveau".AsMemory(), false));

        Assert.Equal(bytes, File.ReadAllBytes(fx.SessionsFile));
        Assert.Equal(backups, fx.Store.ListBackups().Count);
        Assert.True(vault.IsUnlocked);
        TestDocuments.AssertSecrets(fx.Store.Document, vault, secrets);
    }
}
