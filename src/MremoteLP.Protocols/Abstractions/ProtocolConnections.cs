using Microsoft.Web.WebView2.Core;

namespace MremoteLP.Protocols;

public sealed class TerminalDataEventArgs(ReadOnlyMemory<byte> data) : EventArgs
{
    public ReadOnlyMemory<byte> Data { get; } = data;
}

public interface ITerminalConnection : IProtocolConnection
{
    event EventHandler<TerminalDataEventArgs>? DataReceived;

    Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default);

    void Resize(int columns, int rows, int widthPx, int heightPx);
}

public interface ISshConnection : ITerminalConnection
{
    string? ServerVersion { get; }

    string? HostKeyFingerprint { get; }

    IReadOnlyList<ActiveTunnel> SessionTunnels { get; }

    Task<ISftpSession> OpenSftpAsync(CancellationToken ct = default);

    Task<ActiveTunnel> StartTunnelAsync(Core.Model.TunnelDefinition definition, CancellationToken ct = default);
}

public interface IRdpConnection : IProtocolConnection
{
    System.Windows.Forms.Control HostControl { get; }

    bool IsFullScreen { get; }

    string? LastDisconnectReason { get; }

    void SetFullScreen(bool fullScreen);

    void NotifyHostResized(int widthPx, int heightPx);
}

public interface IWebConnection : IProtocolConnection
{
    Uri? NavigationUri { get; }

    string LogicalHost { get; }

    int LogicalPort { get; }

    /// <summary>Certificat serveur refusé (TOFU) : levé sur le thread UI avant l'échec de la navigation.</summary>
    event EventHandler? CertificateRejected;

    Task AttachAsync(CoreWebView2 webView, CancellationToken ct = default);
}
