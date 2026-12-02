using Thor.Core.Model;

namespace Thor.Core.Import.MobaXterm;

/// <summary>Options SSH et RDP d'un signet MobaXterm (indices du 1er groupe « % », 0 = type de session).</summary>
internal static class MobaXtermProtocolOptions
{
    private const int SshPrivateKey = 14;
    private const int RdpAdminConsole = 4;
    private const int RdpRedirectDrives = 6;
    private const int RdpResolution = 10;
    private const int RdpAudio = 16;
    private const int RdpClipboard = 19;
    private const int RdpCredSsp = 24;
    private const int RdpColorDepth = 28;

    public static void ApplyUser(SessionNode session, string user)
    {
        var slash = user.IndexOf('\\');
        if (session.Protocol == ProtocolKind.Rdp && slash > 0 && slash < user.Length - 1)
        {
            session.Settings.Domain = user[..slash];
            session.Settings.Username = user[(slash + 1)..];
            return;
        }

        session.Settings.Username = user;
    }

    public static void ApplySsh(string[] fields, ConnectionSettings settings)
    {
        var key = Field(fields, SshPrivateKey);
        if (!string.IsNullOrWhiteSpace(key) && !key.StartsWith('<'))
        {
            settings.PrivateKeyPath = MobaXtermIniReader.Unescape(key).Replace("_CurrentDrive_", "C:", StringComparison.Ordinal).Trim();
            settings.SshAuthMethod = SshAuthMethod.PrivateKey;
        }
    }

    public static void ApplyRdp(string[] fields, ConnectionSettings settings)
    {
        settings.RdpAdminSession = Bool(fields, RdpAdminConsole);
        settings.RdpRedirectDrives = Bool(fields, RdpRedirectDrives);
        settings.RdpRedirectClipboard = Bool(fields, RdpClipboard);
        settings.RdpUseNla = Bool(fields, RdpCredSsp);
        settings.RdpResolutionMode = Field(fields, RdpResolution) switch
        {
            "0" => RdpResolutionMode.FitToWindow,
            "1" => RdpResolutionMode.FullScreen,
            _ => null,
        };
        settings.RdpAudioMode = Field(fields, RdpAudio) switch
        {
            "0" => RdpAudioMode.None,
            "1" => RdpAudioMode.Local,
            "2" => RdpAudioMode.Remote,
            _ => null,
        };
        settings.RdpColorDepth = Field(fields, RdpColorDepth) switch
        {
            "1" => 8,
            "2" => 16,
            "3" => 24,
            "4" => 32,
            _ => null,
        };
    }

    private static bool? Bool(string[] fields, int index) => Field(fields, index) switch
    {
        "-1" => true,
        "0" => false,
        _ => null,
    };

    private static string? Field(string[] fields, int index) =>
        index >= 0 && index < fields.Length ? fields[index] : null;
}
