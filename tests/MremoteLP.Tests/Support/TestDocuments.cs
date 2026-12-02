using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Security;

namespace MremoteLP.Tests.Support;

internal sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mremotelp-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, true);
        }
        catch (IOException)
        {
        }
    }
}

/// <summary>Store chargé sur un fichier temporaire contenant le document d'exemple (PBKDF2 réduit pour la rapidité).</summary>
internal sealed class StoreFixture : IDisposable
{
    public const int FastIterations = 1000;

    private StoreFixture(TempDir dir, JsonSessionStore store)
    {
        Dir = dir;
        Store = store;
    }

    public TempDir Dir { get; }

    public JsonSessionStore Store { get; }

    public string SessionsFile => Dir.Combine("sessions.json");

    public string KeyFile => Dir.Combine("masterkey.dpapi");

    public static async Task<StoreFixture> CreateAsync(SessionDocument? document = null)
    {
        var dir = new TempDir();
        var store = new JsonSessionStore(dir.Combine("backups"));
        File.WriteAllText(dir.Combine("sessions.json"), SessionJson.Serialize(document ?? TestDocuments.CreateSample()));
        await store.LoadAsync(dir.Combine("sessions.json"));
        return new StoreFixture(dir, store);
    }

    public SecretVault NewVault() => new(Store, KeyFile, FastIterations);

    public void Dispose() => Dir.Dispose();
}

internal static class TestDocuments
{
    public static readonly Guid ProfileId = new("6f1c0b7e-0000-4000-8000-000000000001");
    public static readonly Guid ClientsId = new("00000000-0000-0000-0000-000000000002");
    public static readonly Guid BastionId = new("00000000-0000-0000-0000-000000000010");
    public static readonly Guid WebId = new("00000000-0000-0000-0000-000000000011");
    public static readonly Guid RdpId = new("00000000-0000-0000-0000-000000000012");
    public static readonly Guid EsxiId = new("00000000-0000-0000-0000-000000000013");

    public static SessionDocument CreateSample(int iterations = StoreFixture.FastIterations)
    {
        var doc = SessionDocument.CreateNew();
        doc.Security = SecurityHeader.CreateDefault(iterations);
        doc.Root.Settings.SshKeepAliveSeconds = 45;
        doc.CredentialProfiles.Add(new CredentialProfile { Id = ProfileId, Name = "Admin", Username = "admin", Domain = "CORP" });
        var clients = new FolderNode
        {
            Id = ClientsId,
            Name = "Clients",
            Settings = new ConnectionSettings { CredentialProfileId = ProfileId, Color = "#2E7D32", Port = 2222 },
        };
        clients.Children.Add(new SessionNode { Id = BastionId, Name = "bastion", Host = "bastion.corp.local", Settings = new ConnectionSettings { Username = "jump" } });
        var web = new SessionNode
        {
            Id = WebId,
            Name = "srv-web-01",
            Host = "10.0.0.5",
            IsFavorite = true,
            Notes = "Serveur de préproduction",
            Settings = new ConnectionSettings { SshAuthMethod = SshAuthMethod.PrivateKey, JumpHostChain = [BastionId] },
        };
        web.Tunnels.Add(new TunnelDefinition { Kind = TunnelKind.Local, BindPort = 8080, DestinationHost = "localhost", DestinationPort = 80 });
        clients.Children.Add(web);
        doc.Root.Children.Add(clients);
        doc.Root.Children.Add(new SessionNode { Id = RdpId, Name = "srv-ad", Protocol = ProtocolKind.Rdp, Host = "srv-ad.corp.local" });
        doc.Root.Children.Add(new SessionNode { Id = EsxiId, Name = "esxi01", Protocol = ProtocolKind.Web, Host = "esxi01.corp.local" });
        doc.RebuildParents();
        return doc;
    }

    /// <summary>Renseigne 4 secrets chiffrés (profil, dossier, deux sessions) ; retourne id -> texte clair attendu.</summary>
    public static Dictionary<string, string> SeedSecrets(SessionDocument doc, ISecretProtector protector)
    {
        var web = doc.FindSession(WebId)!;
        var bastion = doc.FindSession(BastionId)!;
        var clients = (FolderNode)doc.FindNode(ClientsId)!;
        var profile = doc.FindProfile(ProfileId)!;
        profile.PasswordEnc = protector.Protect("profil-é-1");
        clients.Settings.PasswordEnc = protector.Protect("dossier-2");
        bastion.Settings.PasswordEnc = protector.Protect("bastion-3");
        web.Settings.PrivateKeyPassphraseEnc = protector.Protect("phrase-4");
        return new Dictionary<string, string>
        {
            ["profile"] = "profil-é-1",
            ["folder"] = "dossier-2",
            ["bastion"] = "bastion-3",
            ["web"] = "phrase-4",
        };
    }

    public static Dictionary<string, string?> ReadSecrets(SessionDocument doc) => new()
    {
        ["profile"] = doc.FindProfile(ProfileId)!.PasswordEnc,
        ["folder"] = doc.FindNode(ClientsId)!.Settings.PasswordEnc,
        ["bastion"] = doc.FindSession(BastionId)!.Settings.PasswordEnc,
        ["web"] = doc.FindSession(WebId)!.Settings.PrivateKeyPassphraseEnc,
    };

    public static void AssertSecrets(SessionDocument doc, ISecretProtector protector, Dictionary<string, string> expected)
    {
        foreach (var (key, enc) in ReadSecrets(doc))
        {
            Assert.True(SecretFormat.IsProtected(enc), key);
            using var secret = protector.Unprotect(enc);
            Assert.Equal(expected[key], secret!.Reveal());
        }
    }
}
