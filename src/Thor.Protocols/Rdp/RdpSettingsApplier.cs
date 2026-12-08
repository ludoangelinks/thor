using AxMSTSCLib;
using Thor.Core.Inheritance;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Rdp;
using Thor.Core.Security;
using MSTSCLib;

namespace Thor.Protocols;

/// <summary>Identifiants de passerelle RD Gateway à appliquer (jamais journalisés).</summary>
internal sealed record RdpGatewayCredentials(string? Username, string? Domain, SecretValue? Password);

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
        Size hostSize,
        RdpGatewayCredentials? gateway = null)
    {
        rdp.Server = server;
        rdp.UserName = username ?? string.Empty;
        rdp.Domain = domain ?? string.Empty;

        var advanced = rdp.AdvancedSettings9;
        advanced.RDPPort = port;
        advanced.EnableCredSspSupport = session.RdpUseNla;
        advanced.NegotiateSecurityLayer = true;
        advanced.AuthenticationLevel = RdpGatewayOptions.ServerAuthenticationLevel(session.RdpLoadBalanceInfo);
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
        UseRedirectionServerName(rdp);
        ApplyBrokerAndGateway(rdp, session, gateway);

        rdp.ColorDepth = NormalizeColorDepth(session.RdpColorDepth);

        var (width, height) = ComputeDesktopSize(session, hostSize);
        rdp.DesktopWidth = width;
        rdp.DesktopHeight = height;
    }

    private static void ApplyBrokerAndGateway(
        AxMsRdpClient9NotSafeForScripting rdp, ResolvedSession session, RdpGatewayCredentials? gateway)
    {
        var lbi = RdpGatewayOptions.NormalizeLoadBalanceInfo(session.RdpLoadBalanceInfo);
        if (lbi is not null)
        {
            TrySet("LoadBalanceInfo", () => rdp.AdvancedSettings9.LoadBalanceInfo = RdpGatewayOptions.EncodeLoadBalanceInfo(lbi));
        }

        var active = RdpGatewayOptions.IsGatewayActive(session);
        TrySet("GatewayProfileUsageMethod", () => rdp.TransportSettings3.GatewayProfileUsageMethod = 1);
        TrySet("GatewayUsageMethod", () => rdp.TransportSettings3.GatewayUsageMethod =
            active ? (uint)RdpGatewayOptions.ToUsageMethod(session.RdpGatewayUsage) : 0u);
        if (!active)
        {
            return;
        }

        var (host, port) = RdpGatewayOptions.ParseGatewayEndpoint(session.RdpGatewayHostname!);
        var hostname = port == RdpGatewayOptions.DefaultGatewayPort ? host : host + ":" + port;
        TrySet("GatewayHostname", () => rdp.TransportSettings3.GatewayHostname = hostname);
        TrySet("GatewayCredsSource", () => rdp.TransportSettings3.GatewayCredsSource = 0);
        var shared = session.RdpGatewayCredentials == RdpGatewayCredentialsMode.SameAsSession;
        TrySet("GatewayCredSharing", () => rdp.TransportSettings3.GatewayCredSharing = shared ? 1u : 0u);
        if (!shared && gateway is not null)
        {
            TrySet("GatewayUsername", () => rdp.TransportSettings3.GatewayUsername = gateway.Username ?? string.Empty);
            TrySet("GatewayDomain", () => rdp.TransportSettings3.GatewayDomain = gateway.Domain ?? string.Empty);
            var plain = gateway.Password is { IsEmpty: false } ? gateway.Password.Reveal() : string.Empty;
            TrySet("GatewayPassword", () => rdp.TransportSettings3.GatewayPassword = plain);
        }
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

    /// <summary>
    /// Après une redirection (broker, batterie), authentifie l'hôte cible sous son propre nom ;
    /// sinon Kerberos présente le ticket du broker et la cible refuse (« même batterie », code 5383).
    /// </summary>
    private static void UseRedirectionServerName(AxMsRdpClient9NotSafeForScripting rdp)
    {
        if (rdp.GetOcx() is IMsRdpPreferredRedirectionInfo info)
        {
            TrySet("UseRedirectionServerName", () => info.UseRedirectionServerName = true);
        }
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
