using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Security;
using MremoteLP.Tests.Support;

namespace MremoteLP.Tests.Persistence;

public class SchemaMigrationTests
{
    private static string V1Path => Path.Combine(AppContext.BaseDirectory, "TestData", "sessions-v1.json");

    [Fact]
    public async Task V1File_MigratedToV2_AndPreMigrationBackup()
    {
        using var dir = new TempDir();
        var file = dir.Combine("sessions.json");
        File.Copy(V1Path, file);
        var original = File.ReadAllText(file);
        var store = new JsonSessionStore(dir.Combine("backups"));

        var result = await store.LoadAsync(file);

        Assert.True(result.Migrated);
        Assert.False(result.Created);
        Assert.Equal(1, result.FromSchemaVersion);
        Assert.NotNull(result.PreMigrationBackupPath);
        Assert.Contains("sessions-premigration-v1-", Path.GetFileName(result.PreMigrationBackupPath));
        Assert.Equal(original, File.ReadAllText(result.PreMigrationBackupPath!));

        var doc = store.Document;
        Assert.Equal(2, doc.SchemaVersion);
        Assert.Equal(SessionDocument.RootId, doc.Root.Id);
        Assert.Equal("Connexions", doc.Root.Name);
        Assert.Equal(2, doc.Root.Children.Count);
        Assert.Single(doc.CredentialProfiles);
        Assert.Empty(doc.KnownHosts);
        Assert.Empty(doc.TrustedCertificates);
        Assert.Equal(4, doc.EnumerateSessions().Count() + doc.EnumerateNodes().OfType<FolderNode>().Count(f => f != doc.Root) - 0);
        var web = doc.FindSession(TestDocuments.WebId)!;
        Assert.Equal(SshAuthMethod.PrivateKey, web.Settings.SshAuthMethod);
        Assert.Equal(2222, web.Settings.Port);
        Assert.Same(doc.FindNode(TestDocuments.ClientsId), web.Parent);
        Assert.Single(web.Tunnels);

        var written = File.ReadAllText(file);
        Assert.Contains("\"schemaVersion\": 2", written);
        Assert.DoesNotContain("\"nodes\"", written);
        Assert.Empty(store.ListBackups());
    }

    [Fact]
    public async Task CurrentVersion_NoMigration()
    {
        using var fx = await StoreFixture.CreateAsync();
        var store = new JsonSessionStore(fx.Dir.Combine("backups2"));

        var result = await store.LoadAsync(fx.SessionsFile);

        Assert.False(result.Migrated);
        Assert.Null(result.PreMigrationBackupPath);
        Assert.False(Directory.Exists(fx.Dir.Combine("backups2")) && Directory.EnumerateFiles(fx.Dir.Combine("backups2")).Any());
        Assert.Equal(SessionDocument.CurrentSchemaVersion, store.Document.SchemaVersion);
    }

    [Fact]
    public async Task FutureVersion_Throws()
    {
        using var dir = new TempDir();
        var file = dir.Combine("sessions.json");
        File.WriteAllText(file, "{\"schemaVersion\":3}");
        var store = new JsonSessionStore(dir.Combine("backups"));

        var ex = await Assert.ThrowsAsync<UnsupportedSchemaVersionException>(() => store.LoadAsync(file));

        Assert.Equal(3, ex.Version);
        Assert.Equal("{\"schemaVersion\":3}", File.ReadAllText(file));
    }

    [Fact]
    public async Task CorruptFile_Throws_AndIsLeftUntouched()
    {
        using var dir = new TempDir();
        var file = dir.Combine("sessions.json");
        File.WriteAllText(file, "{ pas du json");
        var store = new JsonSessionStore(dir.Combine("backups"));

        await Assert.ThrowsAsync<SessionFileCorruptException>(() => store.LoadAsync(file));

        Assert.Equal("{ pas du json", File.ReadAllText(file));
    }
}
