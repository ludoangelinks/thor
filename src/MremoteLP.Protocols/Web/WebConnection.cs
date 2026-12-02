using Microsoft.Web.WebView2.Core;
using MremoteLP.Core.Inheritance;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Security;

namespace MremoteLP.Protocols;

/// <summary>Connexion Web : calcule l'URI cible (avec rebond éventuel) ; la navigation est faite par l'App.</summary>
public sealed class WebConnection : IWebConnection
{
    private readonly ConnectionContext _context;
    private readonly List<WebCertificateGuard> _guards = [];
    private readonly List<WebCredentialFiller> _fillers = [];
    private JumpChainLease? _lease;

    public WebConnection(ConnectionContext context)
    {
        _context = context;
        Session = context.Session;
        LogicalHost = Session.Host.ToLowerInvariant();
        LogicalPort = Session.Port;
    }

    public Guid ConnectionId { get; } = Guid.NewGuid();

    public ProtocolKind Protocol => ProtocolKind.Web;

    public ResolvedSession Session { get; }

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    public string? LastError { get; private set; }

    public Uri? NavigationUri { get; private set; }

    public string LogicalHost { get; }

    public int LogicalPort { get; }

    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    public event EventHandler? CertificateRejected;

    public async Task ConnectAsync(CancellationToken ct)
    {
        if (State is ConnectionState.Connecting or ConnectionState.Connected)
        {
            return;
        }

        LastError = null;
        SetState(ConnectionState.Connecting, null);
        try
        {
            if (!_context.WebEnvironment.TryGetRuntimeVersion(out _))
            {
                throw new WebView2RuntimeMissingException();
            }

            await ReleaseLeaseAsync();
            var host = Session.Host;
            var port = Session.Port;
            if (Session.JumpHostChain.Count > 0)
            {
                _lease = await _context.Tunnels.OpenJumpChainAsync(
                    Session.JumpHostChain, Session.Host, Session.Port, ConnectionId, Session.Name, _context, ct);
                host = _lease.LocalHost;
                port = _lease.LocalPort;
            }

            NavigationUri = BuildUri(host, port);
            SetState(ConnectionState.Connected, null);
        }
        catch (OperationCanceledException)
        {
            await ReleaseLeaseAsync();
            SetState(ConnectionState.Disconnected, "Connexion annulée.");
            throw;
        }
        catch (Exception ex)
        {
            await ReleaseLeaseAsync();
            LastError = ex is WebView2RuntimeMissingException ? ex.Message : "Connexion Web impossible : " + ex.Message;
            AppLog.Warn("Échec de connexion Web (" + Session.Name + ")", ex);
            SetState(ConnectionState.Failed, LastError);
            throw;
        }
    }

    public Task AttachAsync(CoreWebView2 webView, CancellationToken ct = default)
    {
        var guard = new WebCertificateGuard(_context, LogicalHost, LogicalPort, _lease?.LocalPort);
        guard.Rejected += (_, _) => CertificateRejected?.Invoke(this, EventArgs.Empty);
        guard.Attach(webView);
        _guards.Add(guard);

        var filler = new WebCredentialFiller(Session.Username, UnprotectPassword(), [LogicalHost, NavigationUri?.Host ?? string.Empty]);
        filler.Attach(webView);
        _fillers.Add(filler);
        return Task.CompletedTask;
    }

    private SecretValue? UnprotectPassword()
    {
        try
        {
            return _context.Secrets.Unprotect(Session.PasswordEnc);
        }
        catch (SecretsLockedException)
        {
            return null;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Mot de passe Web illisible (" + Session.Name + ")", ex);
            return null;
        }
    }

    public async Task DisconnectAsync()
    {
        if (State == ConnectionState.Disconnected)
        {
            return;
        }

        SetState(ConnectionState.Disconnecting, null);
        DetachGuards();
        await ReleaseLeaseAsync();
        SetState(ConnectionState.Disconnected, null);
    }

    public async ValueTask DisposeAsync()
    {
        DetachGuards();
        await ReleaseLeaseAsync();
    }

    private Uri BuildUri(string host, int port)
    {
        var scheme = string.Equals(Session.WebScheme, "http", StringComparison.OrdinalIgnoreCase) ? "http" : "https";
        var path = string.IsNullOrEmpty(Session.WebPath) ? "/" : Session.WebPath;
        if (!path.StartsWith('/'))
        {
            path = "/" + path;
        }

        var builder = new UriBuilder(scheme, host, port) { Path = string.Empty };
        var query = string.Empty;
        var queryIndex = path.IndexOf('?');
        if (queryIndex >= 0)
        {
            query = path[queryIndex..];
            path = path[..queryIndex];
        }

        return new Uri(builder.Uri.GetLeftPart(UriPartial.Authority) + path + query);
    }

    private void DetachGuards()
    {
        foreach (var guard in _guards)
        {
            guard.Detach();
        }

        _guards.Clear();
        foreach (var filler in _fillers)
        {
            filler.Detach();
        }

        _fillers.Clear();
    }

    private async Task ReleaseLeaseAsync()
    {
        var lease = Interlocked.Exchange(ref _lease, null);
        if (lease is not null)
        {
            await lease.DisposeAsync();
        }
    }

    private void SetState(ConnectionState newState, string? message)
    {
        var old = State;
        if (old == newState)
        {
            return;
        }

        State = newState;
        StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(old, newState, message));
    }
}
