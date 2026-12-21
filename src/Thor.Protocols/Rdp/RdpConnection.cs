using AxMSTSCLib;
using Thor.Core.Inheritance;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Rdp;
using Thor.Core.Security;
using Timer = System.Windows.Forms.Timer;

namespace Thor.Protocols;

/// <summary>Connexion RDP via le contrôle ActiveX mstscax. Tout s'exécute sur le thread UI (STA).</summary>
public sealed class RdpConnection : IRdpConnection
{
    private const int MaxAuthAttempts = 3;
    private readonly ConnectionContext _context;
    private readonly AxMsRdpClient9NotSafeForScripting _rdp;
    private readonly Timer _resizeTimer = new() { Interval = 400 };
    private TaskCompletionSource? _connectTcs;
    private TaskCompletionSource? _disconnectedTcs;
    private JumpChainLease? _lease;
    private Size _hostSize = Size.Empty;
    private bool _loginComplete;
    private bool _disconnectRequested;
    private bool _disposed;
    private bool _smartSizingFallback;

    public RdpConnection(ConnectionContext context)
    {
        _context = context;
        Session = context.Session;
        _rdp = new AxMsRdpClient9NotSafeForScripting { Dock = DockStyle.Fill };
        _rdp.OnConnected += (_, _) => HandleConnected();
        _rdp.OnLoginComplete += (_, _) =>
        {
            _loginComplete = true;
            AppLog.Info($"RDP connecté ({Session.Name})");
        };
        _rdp.OnDisconnected += (_, e) => HandleDisconnected(e.discReason);
        _rdp.OnFatalError += (_, e) => LastDisconnectReason = $"Erreur fatale du client RDP (code {e.errorCode}).";
        _rdp.OnRequestGoFullScreen += (_, _) => SetFullScreen(true);
        _rdp.OnRequestLeaveFullScreen += (_, _) => SetFullScreen(false);
        _resizeTimer.Tick += (_, _) => ApplyResize();
    }

    public Guid ConnectionId { get; } = Guid.NewGuid();

    public ProtocolKind Protocol => ProtocolKind.Rdp;

    public ResolvedSession Session { get; }

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    public string? LastError { get; private set; }

    public string? LastDisconnectReason { get; private set; }

    public System.Windows.Forms.Control HostControl => _rdp;

    public bool IsFullScreen => _rdp.IsHandleCreated && _rdp.FullScreen;

    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    public async Task ConnectAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (State is ConnectionState.Connecting or ConnectionState.Connected)
        {
            return;
        }

        if (!_rdp.IsHandleCreated)
        {
            Fail("Le contrôle Bureau à distance n'est pas encore affiché : ouvrez l'onglet avant de se connecter.");
            throw new InvalidOperationException(LastError);
        }

        LastError = null;
        LastDisconnectReason = null;
        _loginComplete = false;
        _disconnectRequested = false;
        SetState(ConnectionState.Connecting, null);
        try
        {
            await ReleaseLeaseAsync();
            var (server, port) = await ResolveEndpointAsync(ct);
            var gatewayActive = RdpGatewayOptions.IsGatewayActive(Session);
            if (Session.JumpHostChain.Count > 0 && Session.RdpGatewayUsage != RdpGatewayUsage.Never)
            {
                AppLog.Info("Passerelle RD ignorée : un rebond SSH est configuré (" + Session.Name + ")");
            }

            if (gatewayActive)
            {
                var (gwHost, gwPort) = RdpGatewayOptions.ParseGatewayEndpoint(Session.RdpGatewayHostname!);
                var gwErr = await TcpReachability.CheckAsync(gwHost, gwPort, TcpReachability.DefaultTimeout, ct);
                if (gwErr is not null)
                {
                    throw new InvalidOperationException("Passerelle Bureau à distance injoignable : " + gwErr);
                }
            }
            else if (Session.JumpHostChain.Count == 0)
            {
                var err = await TcpReachability.CheckAsync(Session.Host, Session.Port, TcpReachability.DefaultTimeout, ct);
                if (err is not null)
                {
                    throw new InvalidOperationException(err);
                }
            }

            ct.ThrowIfCancellationRequested();
            RdpGatewayCredentials? gatewayCreds = null;
            if (gatewayActive && Session.RdpGatewayCredentials != RdpGatewayCredentialsMode.SameAsSession)
            {
                gatewayCreds = await ResolveGatewayCredentialsAsync(ct);
            }

            string? retryReason = null;
            string? lastUsername = null;
            string? lastDomain = null;
            for (var attempt = 1; attempt <= MaxAuthAttempts; attempt++)
            {
                var (username, domain, password) = await ResolveCredentialsAsync(retryReason, lastUsername, lastDomain, ct);
                lastUsername = username;
                lastDomain = domain;
                using (password)
                {
                    RdpSettingsApplier.Apply(_rdp, Session, server, port, username, domain, password, _hostSize, gatewayCreds);
                }

                ct.ThrowIfCancellationRequested();
                _disconnectRequested = false;
                var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _connectTcs = tcs;
                using var registration = ct.Register(() => _rdp.BeginInvoke(new Action(CancelConnecting)));
                try
                {
                    _rdp.Connect();
                    await tcs.Task;
                    break;
                }
                catch (RdpAuthenticationFailedException ex) when (attempt < MaxAuthAttempts)
                {
                    await Task.Yield();
                    retryReason = ex.Message;
                }
            }
        }
        catch (OperationCanceledException)
        {
            await CleanupAfterFailureAsync();
            SetState(ConnectionState.Disconnected, "Connexion annulée.");
            throw;
        }
        catch (Exception ex)
        {
            await CleanupAfterFailureAsync();
            if (State != ConnectionState.Failed)
            {
                Fail(ex is InvalidOperationException ? ex.Message : "Connexion RDP impossible : " + ex.Message);
            }

            AppLog.Warn("Échec de connexion RDP (" + Session.Name + ")", ex);
            throw;
        }
    }

    public async Task DisconnectAsync()
    {
        if (_disposed)
        {
            return;
        }

        _resizeTimer.Stop();
        _disconnectRequested = true;
        if (_rdp.IsHandleCreated && State is ConnectionState.Connected or ConnectionState.Connecting)
        {
            SetState(ConnectionState.Disconnecting, null);
            try
            {
                _rdp.Disconnect();
            }
            catch (Exception ex)
            {
                AppLog.Warn("Déconnexion RDP", ex);
            }
        }

        await ReleaseLeaseAsync();
        if (State != ConnectionState.Disconnected)
        {
            SetState(ConnectionState.Disconnected, null);
        }
    }

    public void SetFullScreen(bool fullScreen)
    {
        if (_rdp.IsHandleCreated && State == ConnectionState.Connected)
        {
            _rdp.FullScreen = fullScreen;
        }
    }

    public void NotifyHostResized(int widthPx, int heightPx)
    {
        _hostSize = new Size(widthPx, heightPx);
        if (State == ConnectionState.Connected && Session.RdpResolutionMode == RdpResolutionMode.FitToWindow)
        {
            _resizeTimer.Stop();
            _resizeTimer.Start();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        var wasActive = State == ConnectionState.Connected;
        _disconnectedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await DisconnectAsync();
        if (wasActive)
        {
            // libérer un contrôle encore connecté bloque le thread UI : on attend la déconnexion asynchrone
            try
            {
                await _disconnectedTcs.Task.WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (TimeoutException)
            {
                AppLog.Warn("Déconnexion RDP lente : libération forcée (" + Session.Name + ")");
            }
        }

        _disposed = true;
        _resizeTimer.Dispose();
        try
        {
            _rdp.Dispose();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Libération du contrôle RDP", ex);
        }
    }

    private void ApplyResize()
    {
        _resizeTimer.Stop();
        if (State != ConnectionState.Connected || !_loginComplete || _hostSize.Width < 200 || _hostSize.Height < 200 || IsFullScreen)
        {
            return;
        }

        if (_smartSizingFallback)
        {
            return;
        }

        try
        {
            var w = (uint)_hostSize.Width;
            var h = (uint)_hostSize.Height;
            _rdp.UpdateSessionDisplaySettings(w, h, w, h, 0, 100, 100);
        }
        catch (Exception ex)
        {
            AppLog.Warn("UpdateSessionDisplaySettings indisponible, repli sur SmartSizing", ex);
            _smartSizingFallback = true;
            try
            {
                _rdp.AdvancedSettings9.SmartSizing = true;
            }
            catch (Exception inner)
            {
                AppLog.Warn("SmartSizing indisponible", inner);
            }
        }
    }

    private void HandleConnected()
    {
        SetState(ConnectionState.Connected, null);
        _connectTcs?.TrySetResult();
        if (RdpSettingsApplier.WantsFullScreen(Session))
        {
            SetFullScreen(true);
        }
    }

    private void HandleDisconnected(int reason)
    {
        _disconnectedTcs?.TrySetResult();
        _resizeTimer.Stop();
        _loginComplete = false;
        string? system = null;
        try
        {
            system = _rdp.GetErrorDescription((uint)reason, (uint)_rdp.ExtendedDisconnectReason);
        }
        catch (Exception)
        {
            // description système indisponible : la table française suffit
        }

        var text = RdpDisconnectReasons.Describe(reason, system, RdpGatewayOptions.IsGatewayActive(Session));
        LastDisconnectReason = text;
        AppLog.Info($"RDP déconnecté ({Session.Name}) : code {reason}{(_disconnectRequested ? ", demandé par Thor" : string.Empty)} — {text}");
        if (State == ConnectionState.Connecting && !_disconnectRequested && RdpDisconnectReasons.IsAuthenticationFailure(reason))
        {
            _connectTcs?.TrySetException(new RdpAuthenticationFailedException(text));
            return;
        }

        if (_disconnectRequested || RdpDisconnectReasons.IsNormalDisconnect(reason))
        {
            SetState(ConnectionState.Disconnected, text);
        }
        else
        {
            Fail(text);
        }

        _connectTcs?.TrySetException(new InvalidOperationException(text));
        _ = ReleaseLeaseAsync();
    }

    private void CancelConnecting()
    {
        _disconnectRequested = true;
        try
        {
            _rdp.Disconnect();
        }
        catch (Exception)
        {
            // contrôle déjà déconnecté
        }

        _connectTcs?.TrySetCanceled();
    }

    private async Task<(string? Username, string? Domain, SecretValue? Password)> ResolveCredentialsAsync(
        string? retryReason, string? lastUsername, string? lastDomain, CancellationToken ct)
    {
        if (retryReason is not null)
        {
            var retry = await _context.Interaction.RequestCredentialsAsync(
                new CredentialRequest(
                    Session.SessionId == Guid.Empty ? null : Session.SessionId,
                    Session.Name,
                    Session.Host,
                    lastUsername ?? Session.Username,
                    lastDomain ?? Session.Domain,
                    true,
                    retryReason + " Saisissez de nouveau vos identifiants."),
                ct);
            if (retry is null)
            {
                throw new OperationCanceledException("Saisie des identifiants annulée.");
            }

            return (retry.Username, retry.Domain, retry.Password);
        }

        var username = Session.Username;
        var domain = Session.Domain;
        SecretValue? password = null;
        try
        {
            password = _context.Secrets.Unprotect(Session.PasswordEnc);
        }
        catch (SecretsLockedException)
        {
            password = null;
        }

        if (!string.IsNullOrEmpty(username) && password is { IsEmpty: false })
        {
            return (username, domain, password);
        }

        password?.Dispose();
        var response = await _context.Interaction.RequestCredentialsAsync(
            new CredentialRequest(
                Session.SessionId == Guid.Empty ? null : Session.SessionId,
                Session.Name,
                Session.Host,
                username,
                domain,
                true,
                "Identifiants requis pour la connexion Bureau à distance."),
            ct);
        if (response is null)
        {
            throw new OperationCanceledException("Saisie des identifiants annulée.");
        }

        return (response.Username, response.Domain, response.Password);
    }

    private async Task<RdpGatewayCredentials> ResolveGatewayCredentialsAsync(CancellationToken ct)
    {
        if (Session.RdpGatewayCredentials == RdpGatewayCredentialsMode.Own)
        {
            SecretValue? password = null;
            try
            {
                password = _context.Secrets.Unprotect(Session.RdpGatewayPasswordEnc);
            }
            catch (SecretsLockedException)
            {
                password = null;
            }

            if (!string.IsNullOrEmpty(Session.RdpGatewayUsername) && password is { IsEmpty: false })
            {
                return new RdpGatewayCredentials(Session.RdpGatewayUsername, Session.RdpGatewayDomain, password);
            }

            password?.Dispose();
        }

        // Prompt (ou identifiants propres incomplets) : jamais enregistré dans la session (SessionId null).
        var response = await _context.Interaction.RequestCredentialsAsync(
            new CredentialRequest(
                null,
                Session.Name,
                Session.RdpGatewayHostname ?? string.Empty,
                Session.RdpGatewayUsername,
                Session.RdpGatewayDomain,
                true,
                $"Identifiants de la passerelle Bureau à distance « {Session.RdpGatewayHostname} »"),
            ct);
        if (response is null)
        {
            throw new OperationCanceledException("Saisie des identifiants de la passerelle annulée.");
        }

        return new RdpGatewayCredentials(response.Username, response.Domain, response.Password);
    }

    private async Task<(string Server, int Port)> ResolveEndpointAsync(CancellationToken ct)
    {
        if (Session.JumpHostChain.Count == 0)
        {
            return (Session.Host, Session.Port);
        }

        _lease = await _context.Tunnels.OpenJumpChainAsync(
            Session.JumpHostChain, Session.Host, Session.Port, ConnectionId, Session.Name, _context, ct);
        return (_lease.LocalHost, _lease.LocalPort);
    }

    private async Task ReleaseLeaseAsync()
    {
        var lease = Interlocked.Exchange(ref _lease, null);
        if (lease is not null)
        {
            await lease.DisposeAsync();
        }
    }

    private async Task CleanupAfterFailureAsync()
    {
        try
        {
            if (_rdp.IsHandleCreated && _rdp.Connected != 0)
            {
                _disconnectRequested = true;
                _rdp.Disconnect();
            }
        }
        catch (Exception)
        {
            // rien à nettoyer de plus
        }

        await ReleaseLeaseAsync();
    }

    private void Fail(string message)
    {
        LastError = message;
        SetState(ConnectionState.Failed, message);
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

internal sealed class RdpAuthenticationFailedException(string message) : InvalidOperationException(message);
