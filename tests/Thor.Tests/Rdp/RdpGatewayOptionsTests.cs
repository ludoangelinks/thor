using System.Text;
using Thor.Core.Inheritance;
using Thor.Core.Model;
using Thor.Core.Rdp;

namespace Thor.Tests.Rdp;

public class RdpGatewayOptionsTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData("Collection1", RdpGatewayOptions.CollectionPrefix + "Collection1")]
    [InlineData(" tsv://MS Terminal Services Plugin.1.X ", "tsv://MS Terminal Services Plugin.1.X")]
    public void Normalize_gere_collection_et_valeur_complete(string? input, string? expected) =>
        Assert.Equal(expected, RdpGatewayOptions.NormalizeLoadBalanceInfo(input));

    [Theory]
    [InlineData("tsv://ab")]
    [InlineData("tsv://abc")]
    public void Encode_longueur_paire_et_crlf(string value)
    {
        var encoded = RdpGatewayOptions.EncodeLoadBalanceInfo(value);
        var original = Encoding.UTF8.GetString(Encoding.Unicode.GetBytes(encoded));
        Assert.EndsWith("\r\n", original);
        Assert.Equal(0, (original.Length - 2) % 2);
        Assert.StartsWith(value, original);
    }

    [Theory]
    [InlineData(null, 2u)]
    [InlineData("  ", 2u)]
    [InlineData("Stas", 0u)]
    [InlineData("tsv://MS Terminal Services Plugin.1.Stas", 0u)]
    public void ServerAuthenticationLevel_desactive_la_verification_seulement_via_un_broker(string? lbi, uint expected) =>
        Assert.Equal(expected, RdpGatewayOptions.ServerAuthenticationLevel(lbi));

    [Theory]
    [InlineData(RdpGatewayUsage.Never, 0)]
    [InlineData(RdpGatewayUsage.Always, 1)]
    [InlineData(RdpGatewayUsage.Detect, 2)]
    public void ToUsageMethod_mappe_les_valeurs(RdpGatewayUsage usage, int expected) =>
        Assert.Equal(expected, RdpGatewayOptions.ToUsageMethod(usage));

    [Theory]
    [InlineData("gw.corp", "gw.corp", 443)]
    [InlineData("gw.corp:8443", "gw.corp", 8443)]
    [InlineData(" gw.corp:abc ", "gw.corp:abc", 443)]
    public void ParseGatewayEndpoint_port_par_defaut(string input, string host, int port) =>
        Assert.Equal((host, port), RdpGatewayOptions.ParseGatewayEndpoint(input));

    [Fact]
    public void IsGatewayActive_exige_usage_hote_et_absence_de_rebond()
    {
        Assert.True(RdpGatewayOptions.IsGatewayActive(Make(RdpGatewayUsage.Always, "gw", [])));
        Assert.False(RdpGatewayOptions.IsGatewayActive(Make(RdpGatewayUsage.Never, "gw", [])));
        Assert.False(RdpGatewayOptions.IsGatewayActive(Make(RdpGatewayUsage.Detect, " ", [])));
        Assert.False(RdpGatewayOptions.IsGatewayActive(Make(RdpGatewayUsage.Always, "gw", [Guid.NewGuid()])));
    }

    private static ResolvedSession Make(RdpGatewayUsage usage, string? host, IReadOnlyList<Guid> jumps) =>
        new(
            SessionId: Guid.NewGuid(), Name: "s", Protocol: ProtocolKind.Rdp, Host: "h", Port: 3389,
            Username: null, Domain: null, PasswordEnc: null, CredentialProfileId: null,
            PrivateKeyPath: null, PrivateKeyPassphraseEnc: null, SshAuthMethod: SshAuthMethod.Password,
            SshKeepAliveSeconds: 0, SshTerminalType: "xterm", JumpHostChain: jumps, Tunnels: [],
            RdpResolutionMode: RdpResolutionMode.FitToWindow, RdpWidth: 1024, RdpHeight: 768, RdpColorDepth: 32,
            RdpUseNla: true, RdpRedirectClipboard: true, RdpRedirectDrives: false, RdpAudioMode: RdpAudioMode.Local,
            RdpAdminSession: false, RdpStartFullScreen: false, WebScheme: "https", WebPath: "/", Color: null,
            Sources: new Dictionary<string, InheritanceSource>(),
            RdpGatewayUsage: usage, RdpGatewayHostname: host);
}
