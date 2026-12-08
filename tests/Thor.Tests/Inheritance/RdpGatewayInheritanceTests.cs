using Thor.Core.Inheritance;
using Thor.Core.Model;
using Thor.Core.Persistence;
using Thor.Tests.Support;

namespace Thor.Tests.Inheritance;

public class RdpGatewayInheritanceTests
{
    [Fact]
    public async Task Resolve_GatewayFields_InheritFromFolder_AndDefaultsApply()
    {
        using var fx = await StoreFixture.CreateAsync();
        var session = fx.Store.Document.FindSession(TestDocuments.WebId)!;
        var folder = new FolderNode
        {
            Name = "Client",
            Settings =
            {
                RdpGatewayUsage = RdpGatewayUsage.Detect,
                RdpGatewayHostname = "gw.exemple.test",
                RdpLoadBalanceInfo = "tsv://MS Terminal Services Plugin.1.Coll",
            },
        };
        SessionTreeOperations.Add(session.Parent!, folder);
        SessionTreeOperations.Move(session, folder, 0);

        var resolved = new InheritanceResolver(fx.Store).Resolve(session);

        Assert.Equal(RdpGatewayUsage.Detect, resolved.RdpGatewayUsage);
        Assert.Equal("gw.exemple.test", resolved.RdpGatewayHostname);
        Assert.Equal("tsv://MS Terminal Services Plugin.1.Coll", resolved.RdpLoadBalanceInfo);
        Assert.Equal(InheritanceSourceKind.Folder, resolved.Sources[nameof(ConnectionSettings.RdpGatewayUsage)].Kind);
        Assert.Equal(RdpGatewayCredentialsMode.SameAsSession, resolved.RdpGatewayCredentials);
        Assert.Equal(InheritanceSourceKind.Default, resolved.Sources[nameof(ConnectionSettings.RdpGatewayCredentials)].Kind);
    }

    [Fact]
    public async Task Resolve_WithoutGatewaySettings_UsesNeverAndSameAsSession()
    {
        using var fx = await StoreFixture.CreateAsync();
        var session = new SessionNode { Name = "x", Host = "h", Protocol = ProtocolKind.Rdp };
        SessionTreeOperations.Add(fx.Store.Document.Root, session);

        var resolved = new InheritanceResolver(fx.Store).Resolve(session);

        Assert.Equal(RdpGatewayUsage.Never, resolved.RdpGatewayUsage);
        Assert.Equal(RdpGatewayCredentialsMode.SameAsSession, resolved.RdpGatewayCredentials);
        Assert.Null(resolved.RdpGatewayHostname);
        Assert.Null(resolved.RdpLoadBalanceInfo);
    }

    [Fact]
    public void Json_RoundTrip_UsesCamelCaseStringEnums_AndOmitsNulls()
    {
        var doc = new SessionDocument();
        var session = new SessionNode { Name = "s", Host = "h", Protocol = ProtocolKind.Rdp };
        session.Settings.RdpGatewayUsage = RdpGatewayUsage.Always;
        session.Settings.RdpGatewayCredentials = RdpGatewayCredentialsMode.SameAsSession;
        session.Settings.RdpGatewayHostname = "gw:8443";
        doc.Root.Children.Add(session);
        doc.RebuildParents();

        var json = SessionJson.Serialize(doc);
        Assert.Contains("\"rdpGatewayUsage\": \"always\"", json);
        Assert.Contains("\"rdpGatewayCredentials\": \"sameAsSession\"", json);
        Assert.Contains("\"rdpGatewayHostname\": \"gw:8443\"", json);
        Assert.DoesNotContain("rdpLoadBalanceInfo", json);
        Assert.DoesNotContain("rdpGatewayPasswordEnc", json);

        var back = SessionJson.Deserialize(json).EnumerateNodes().OfType<SessionNode>().Single();
        Assert.Equal(RdpGatewayUsage.Always, back.Settings.RdpGatewayUsage);
        Assert.Equal(RdpGatewayCredentialsMode.SameAsSession, back.Settings.RdpGatewayCredentials);
        Assert.Null(back.Settings.RdpGatewayUsername);
    }

    [Fact]
    public void InheritableFields_ContainGateway_ButNotCredentialFields()
    {
        Assert.Contains(nameof(ConnectionSettings.RdpGatewayPasswordEnc), InheritableFields.All);
        Assert.DoesNotContain(nameof(ConnectionSettings.RdpGatewayPasswordEnc), InheritableFields.CredentialFields);
    }
}
