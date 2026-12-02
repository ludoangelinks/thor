using AxMSTSCLib;
using MremoteLP.Core.Inheritance;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Security;
using MSTSCLib;

namespace MremoteLP.Protocols;

/// <summary>Applique une session résolue au contrôle ActiveX (thread UI, contrôle hébergé et chargé).</summary>
internal static class RdpSettingsApplier
{
    public static void Apply(
        AxMsRdpClient9NotSafeForScripting rdp,
        ResolvedSession session,
        string server,
        int port,
        string? username,
        string? domain,
        SecretValue? password,
        Size hostSize)
    {
        rdp.Server = server;
        rdp.UserName = username ?? string.Empty;
        rdp.Domain = domain ?? string.Empty;

        var advanced = rdp.AdvancedSettings9;
        advanced.RDPPort = port;
        advanced.EnableCredSspSupport = session.RdpUseNla;
        advanced.NegotiateSecurityLayer = true;
        advanced.AuthenticationLevel = 2;
        advanced.RedirectClipboard = session.RdpRedirectClipboard;
        advanced.RedirectDrives = session.RdpRedirectDrives;
        advanced.AudioRedirectionMode = session.RdpAudioMode switch
        {
            RdpAudioMode.Remote => 1u,
            RdpAudioMode.None => 2u,
            _ => 0u,
        };
        advanced.ConnectToAdministerServer = session.RdpAdminSession;
        advanced.EnableAutoReconnect = true;
        advanced.GrabFocusOnConnect = true;
        advanced.ContainerHandledFullScreen = 0;
        advanced.DisplayConnectionBar = true;
        advanced.PinConnectionBar = false;
        advanced.SmartSizing = false;
        advanced.allowBackgroundInput = 1;

        var plain = password is { IsEmpty: false } ? password.Reveal() : string.Empty;
        if (rdp.GetOcx() is IMsTscNonScriptable nonScriptable)
        {
            nonScriptable.ClearTextPassword = plain;
        }

        DisablePrompts(rdp);

        rdp.ColorDepth = NormalizeColorDepth(session.RdpColorDepth);

        var (width, height) = ComputeDesktopSize(session, hostSize);
        rdp.DesktopWidth = width;
        rdp.DesktopHeight = height;
    }

    private static void DisablePrompts(AxMsRdpClient9NotSafeForScripting rdp)
    {
        if (rdp.GetOcx() is not { } ocx)
        {
            return;
        }

        TrySet("PromptForCredentials", () => ((IMsRdpClientNonScriptable3)ocx).PromptForCredentials = false);
        TrySet("PromptForCredsOnClient", () => ((IMsRdpClientNonScriptable4)ocx).PromptForCredsOnClient = false);
        TrySet("AllowCredentialSaving", () => ((IMsRdpClientNonScriptable4)ocx).AllowCredentialSaving = false);
        TrySet("AllowPromptingForCredentials", () => ((IMsRdpClientNonScriptable5)ocx).AllowPromptingForCredentials = false);
    }

    private static void TrySet(string name, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is InvalidCastException or System.Runtime.InteropServices.COMException)
        {
            AppLog.Warn("Option RDP indisponible : " + name, ex);
        }
    }

    public static bool WantsFullScreen(ResolvedSession session) =>
        session.RdpStartFullScreen || session.RdpResolutionMode == RdpResolutionMode.FullScreen;

    private static (int Width, int Height) ComputeDesktopSize(ResolvedSession session, Size hostSize)
    {
        if (session.RdpResolutionMode == RdpResolutionMode.FullScreen || session.RdpStartFullScreen)
        {
            var bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, session.RdpWidth, session.RdpHeight);
            return (Clamp(bounds.Width), Clamp(bounds.Height));
        }

        if (session.RdpResolutionMode == RdpResolutionMode.FitToWindow && hostSize.Width >= 200 && hostSize.Height >= 200)
        {
            return (Clamp(hostSize.Width), Clamp(hostSize.Height));
        }

        return (Clamp(session.RdpWidth), Clamp(session.RdpHeight));
    }

    private static int Clamp(int value) => Math.Clamp(value, 200, 8192);

    private static int NormalizeColorDepth(int depth) => depth switch
    {
        8 or 15 or 16 or 24 or 32 => depth,
        _ => 32,
    };
}
