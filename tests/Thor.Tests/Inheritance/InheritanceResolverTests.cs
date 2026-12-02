using Thor.Core.Inheritance;
using Thor.Core.Model;
using Thor.Tests.Support;

namespace Thor.Tests.Inheritance;

public class InheritanceResolverTests
{
    [Fact]
    public async Task Resolve_NullField_InheritsFromNearestFolder()
    {
        using var fx = await StoreFixture.CreateAsync();
        var resolver = new InheritanceResolver(fx.Store);

        var resolved = resolver.Resolve(fx.Store.Document.FindSession(TestDocuments.WebId)!);

        Assert.Equal(2222, resolved.Port);
        Assert.Equal(InheritanceSourceKind.Folder, resolved.Sources[nameof(ConnectionSettings.Port)].Kind);
        Assert.Equal(45, resolved.SshKeepAliveSeconds);
        Assert.Equal("#2E7D32", resolved.Color);
        Assert.Equal(SshAuthMethod.PrivateKey, resolved.SshAuthMethod);
        Assert.Equal(InheritanceSourceKind.Own, resolved.Sources[nameof(ConnectionSettings.SshAuthMethod)].Kind);
        Assert.Equal([TestDocuments.BastionId], resolved.JumpHostChain);
        Assert.Single(resolved.Tunnels);
    }

    [Fact]
    public async Task Resolve_FolderWithProtocolDefaultPort_StopsPortInheritance()
    {
        using var fx = await StoreFixture.CreateAsync();
        var session = fx.Store.Document.FindSession(TestDocuments.WebId)!;
        var folder = new FolderNode { Name = "Client", Settings = { Port = ConnectionDefaults.ProtocolDefaultPort } };
        Thor.Core.Persistence.SessionTreeOperations.Add(session.Parent!, folder);
        Thor.Core.Persistence.SessionTreeOperations.Move(session, folder, 0);

        var resolved = new InheritanceResolver(fx.Store).Resolve(session);

        Assert.Equal(22, resolved.Port);
        Assert.Equal(InheritanceSourceKind.Folder, resolved.Sources[nameof(ConnectionSettings.Port)].Kind);
    }

    [Fact]
    public async Task Resolve_WebHostWithFullUrl_SplitsSchemeHostPortAndPath()
    {
        using var fx = await StoreFixture.CreateAsync();
        var resolver = new InheritanceResolver(fx.Store);
        var session = fx.Store.Document.FindSession(TestDocuments.WebId)!;
        session.Protocol = ProtocolKind.Web;
        session.Host = "https://10.155.100.16:4444/ui/?x=1";

        var resolved = resolver.Resolve(session);

        Assert.Equal("10.155.100.16", resolved.Host);
        Assert.Equal(4444, resolved.Port);
        Assert.Equal("https", resolved.WebScheme);
        Assert.Equal("/ui/?x=1", resolved.WebPath);
    }

    [Fact]
    public void WebAddress_ApplyTo_KeepsDefaultPortInherited()
    {
        var session = new SessionNode { Protocol = ProtocolKind.Web, Host = " http://intranet.local/ " };

        Assert.True(WebAddress.TryParse(session.Host, out var url));
        url!.ApplyTo(session);

        Assert.Equal("intranet.local", session.Host);
        Assert.Equal("http", session.Settings.WebScheme);
        Assert.Null(session.Settings.Port);
        Assert.Null(session.Settings.WebPath);
        Assert.False(WebAddress.TryParse("10.0.0.1", out _));
    }

    [Fact]
    public async Task Resolve_FolderProfile_SuppliesCredentials_UnlessOverridden()
    {
        using var fx = await StoreFixture.CreateAsync();
        var resolver = new InheritanceResolver(fx.Store);

        var web = resolver.Resolve(fx.Store.Document.FindSession(TestDocuments.WebId)!);
        Assert.Equal("admin", web.Username);
        Assert.Equal("CORP", web.Domain);
        Assert.Equal(InheritanceSourceKind.Profile, web.Sources[nameof(ConnectionSettings.Username)].Kind);
        Assert.Equal(TestDocuments.ProfileId, web.CredentialProfileId);

        var bastion = resolver.Resolve(fx.Store.Document.FindSession(TestDocuments.BastionId)!);
        Assert.Equal("jump", bastion.Username);
        Assert.Equal(InheritanceSourceKind.Own, bastion.Sources[nameof(ConnectionSettings.Username)].Kind);
        Assert.Equal("CORP", bastion.Domain);

        fx.Store.Document.CredentialProfiles.Clear();
        Assert.Null(resolver.Resolve(fx.Store.Document.FindSession(TestDocuments.WebId)!).Username);
    }

    [Fact]
    public async Task Resolve_NothingSet_UsesProtocolDefaults()
    {
        using var fx = await StoreFixture.CreateAsync();
        var resolver = new InheritanceResolver(fx.Store);

        var rdp = resolver.Resolve(fx.Store.Document.FindSession(TestDocuments.RdpId)!);
        Assert.Equal(3389, rdp.Port);
        Assert.True(rdp.RdpUseNla);
        Assert.Equal(1920, rdp.RdpWidth);
        Assert.Equal(RdpResolutionMode.FitToWindow, rdp.RdpResolutionMode);
        Assert.Equal(InheritanceSourceKind.Default, rdp.Sources[nameof(ConnectionSettings.Port)].Kind);

        var web = fx.Store.Document.FindSession(TestDocuments.EsxiId)!;
        var https = resolver.Resolve(web);
        Assert.Equal(443, https.Port);
        Assert.Equal("/", https.WebPath);
        web.Settings.WebScheme = "http";
        Assert.Equal(80, resolver.Resolve(web).Port);
    }

    [Fact]
    public async Task GetInheritedValue_ReportsSourceLabel()
    {
        using var fx = await StoreFixture.CreateAsync();
        var resolver = new InheritanceResolver(fx.Store);
        var web = fx.Store.Document.FindSession(TestDocuments.WebId)!;
        web.Settings.Port = 9999;

        var inherited = resolver.GetInheritedValue(web, nameof(ConnectionSettings.Port));
        Assert.Equal(2222, inherited.Value);
        Assert.Equal("Dossier « Clients »", inherited.Source.Label);

        var user = resolver.GetInheritedValue(web, nameof(ConnectionSettings.Username));
        Assert.Equal("admin", user.Value);
        Assert.Equal("Profil « Admin »", user.Source.Label);

        var keepAlive = resolver.GetInheritedValue(fx.Store.Document.FindSession(TestDocuments.RdpId)!, nameof(ConnectionSettings.SshKeepAliveSeconds));
        Assert.Equal(45, keepAlive.Value);
        Assert.Equal("Dossier « Connexions »", keepAlive.Source.Label);

        var color = resolver.GetInheritedValue(fx.Store.Document.FindSession(TestDocuments.RdpId)!, nameof(ConnectionSettings.RdpWidth));
        Assert.Equal("Valeur par défaut", color.Source.Label);
    }
}
