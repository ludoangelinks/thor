using MremoteLP.Core.Model;
using MremoteLP.Core.QuickConnect;

namespace MremoteLP.Tests.QuickConnect;

public class QuickConnectParserTests
{
    [Theory]
    [InlineData("ssh user@host:2222", ProtocolKind.Ssh, "host", 2222, "user", null, null, null)]
    [InlineData("ssh host", ProtocolKind.Ssh, "host", null, null, null, null, null)]
    [InlineData("rdp CORP\\admin@srv:3390", ProtocolKind.Rdp, "srv", 3390, "admin", "CORP", null, null)]
    [InlineData("rdp srv", ProtocolKind.Rdp, "srv", null, null, null, null, null)]
    [InlineData("https://h:8443/ui", ProtocolKind.Web, "h", 8443, null, null, "https", "/ui")]
    [InlineData("http://h", ProtocolKind.Web, "h", null, null, null, "http", null)]
    [InlineData("ssh [::1]:22", ProtocolKind.Ssh, "::1", 22, null, null, null, null)]
    [InlineData("SSH  root@10.0.0.1", ProtocolKind.Ssh, "10.0.0.1", null, "root", null, null, null)]
    public void TryParse_ValidInput(string input, ProtocolKind kind, string host, int? port, string? user, string? domain, string? scheme, string? path)
    {
        var ok = QuickConnectParser.TryParse(input, out var request, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(request);
        Assert.Equal(kind, request.Protocol);
        Assert.Equal(host, request.Host);
        Assert.Equal(port, request.Port);
        Assert.Equal(user, request.Username);
        Assert.Equal(domain, request.Domain);
        Assert.Equal(scheme, request.WebScheme);
        Assert.Equal(path, request.WebPath);
    }

    [Theory]
    [InlineData("monserveur")]
    [InlineData("")]
    [InlineData("telnet host")]
    [InlineData("[::1]:22")]
    public void TryParse_NoPrefix_ReturnsFrenchError(string input)
    {
        var ok = QuickConnectParser.TryParse(input, out var request, out var error);

        Assert.False(ok);
        Assert.Null(request);
        Assert.Equal("Préfixe requis : ssh, rdp, http:// ou https://", error);
    }

    [Theory]
    [InlineData("ssh host:99999")]
    [InlineData("ssh host:abc")]
    [InlineData("ssh ")]
    [InlineData("ssh ::1")]
    public void TryParse_InvalidTarget_ReturnsError(string input)
    {
        var ok = QuickConnectParser.TryParse(input, out _, out var error);

        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
