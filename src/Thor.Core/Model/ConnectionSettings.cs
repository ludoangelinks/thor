namespace Thor.Core.Model;

public class ConnectionSettings
{
    public int? Port { get; set; }
    public string? Username { get; set; }
    public string? Domain { get; set; }
    public string? PasswordEnc { get; set; }
    public Guid? CredentialProfileId { get; set; }
    public string? Color { get; set; }
    public SshAuthMethod? SshAuthMethod { get; set; }
    public string? PrivateKeyPath { get; set; }
    public string? PrivateKeyPassphraseEnc { get; set; }
    public int? SshKeepAliveSeconds { get; set; }
    public string? SshTerminalType { get; set; }
    public List<Guid>? JumpHostChain { get; set; }
    public RdpResolutionMode? RdpResolutionMode { get; set; }
    public int? RdpWidth { get; set; }
    public int? RdpHeight { get; set; }
    public int? RdpColorDepth { get; set; }
    public bool? RdpUseNla { get; set; }
    public bool? RdpRedirectClipboard { get; set; }
    public bool? RdpRedirectDrives { get; set; }
    public bool? RdpAdminSession { get; set; }
    public bool? RdpStartFullScreen { get; set; }
    public RdpAudioMode? RdpAudioMode { get; set; }
    public string? RdpLoadBalanceInfo { get; set; }
    public RdpGatewayUsage? RdpGatewayUsage { get; set; }
    public string? RdpGatewayHostname { get; set; }
    public RdpGatewayCredentialsMode? RdpGatewayCredentials { get; set; }
    public string? RdpGatewayUsername { get; set; }
    public string? RdpGatewayDomain { get; set; }
    public string? RdpGatewayPasswordEnc { get; set; }
    public string? WebScheme { get; set; }
    public string? WebPath { get; set; }

    public ConnectionSettings Clone()
    {
        var copy = (ConnectionSettings)MemberwiseClone();
        copy.JumpHostChain = JumpHostChain is null ? null : [.. JumpHostChain];
        return copy;
    }
}
