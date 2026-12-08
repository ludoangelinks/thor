using Thor.Core.Model;
using Thor.Core.Security;

namespace Thor.Tests.Security;

public class GatewaySecretWalkerTests
{
    [Fact]
    public void Transform_AlsoRewritesGatewayPassword()
    {
        var doc = new SessionDocument();
        var session = new SessionNode { Name = "s", Host = "h", Protocol = ProtocolKind.Rdp };
        session.Settings.RdpGatewayPasswordEnc = "enc:v1:factice";
        doc.Root.Children.Add(session);
        doc.RebuildParents();

        SecretFieldWalker.Transform(doc, v => v is null ? null : v + "!");

        Assert.Equal("enc:v1:factice!", session.Settings.RdpGatewayPasswordEnc);
        Assert.Null(session.Settings.PasswordEnc);
    }
}
