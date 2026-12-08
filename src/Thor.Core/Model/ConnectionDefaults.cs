namespace Thor.Core.Model;

public static class ConnectionDefaults
{
    public const SshAuthMethod SshAuth = SshAuthMethod.Auto;
    public const int SshKeepAliveSeconds = 30;
    public const string SshTerminalType = "xterm-256color";
    public const RdpResolutionMode RdpResolution = RdpResolutionMode.FitToWindow;
    public const int RdpWidth = 1920;
    public const int RdpHeight = 1080;
    public const int RdpColorDepth = 32;
    public const bool RdpUseNla = true;
    public const bool RdpRedirectClipboard = true;
    public const bool RdpRedirectDrives = false;
    public const RdpAudioMode RdpAudio = RdpAudioMode.Local;
    public const bool RdpAdminSession = false;
    public const bool RdpStartFullScreen = false;
    public const RdpGatewayUsage RdpGatewayUsage = Model.RdpGatewayUsage.Never;
    public const RdpGatewayCredentialsMode RdpGatewayCredentials = RdpGatewayCredentialsMode.SameAsSession;
    public const string WebScheme = "https";
    public const string WebPath = "/";

    /// <summary>Port 0 enregistré : port par défaut du protocole, sans hériter du dossier parent.</summary>
    public const int ProtocolDefaultPort = 0;

    public static int DefaultPort(ProtocolKind protocol, string? webScheme) => protocol switch
    {
        ProtocolKind.Ssh => 22,
        ProtocolKind.Rdp => 3389,
        _ => string.Equals(webScheme ?? WebScheme, "https", StringComparison.OrdinalIgnoreCase) ? 443 : 80,
    };
}
