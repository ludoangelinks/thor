using MremoteLP.Core.Inheritance;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace MremoteLP.Protocols;

/// <summary>Connexion SSH : shell PTY, rebonds, tunnels automatiques et ouverture SFTP.</summary>
public sealed class SshConnection(ConnectionContext context) : ISshConnection
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<ActiveTunnel> _sessionTunnels = [];
    private readonly List<ISftpSession> _sftpSessions = [];
    private SshHandle? _handle;
    private JumpChainLease? _lease;
    private ShellStream? _shell;
    private CancellationTokenSource? _readCts;
    private int _cols = 80, _rows = 24, _widthPx, _heightPx;
    private bool _disconnectRequested;

    public Guid ConnectionId { get; } = Guid.NewGuid();

    public ProtocolKind Protocol => ProtocolKind.Ssh;

    public ResolvedSession Session { get; } = context.Session;

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    public string? LastError { get; private set; }

    public string? ServerVersion { get; private set; }

    public string? HostKeyFingerprint => _handle?.Fingerprint;

    public IReadOnlyList<ActiveTunnel> SessionTunnels
    {
        get
        {
            lock (_sessionTunnels)
            {
                return _sessionTunnels.ToList();
            }
        }
    }

    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    public event EventHandler<TerminalDataEventArgs>? DataReceived;

    public async Task ConnectAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (State == ConnectionState.Connected)
            {
                return;
            }

            await CleanupAsync().ConfigureAwait(false);
            _disconnectRequested = false;
            LastError = null;
            SetState(ConnectionState.Connecting, null);
            await Task.Run(() => ConnectCoreAsync(ct), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await CleanupAsync().ConfigureAwait(false);
            SetState(ConnectionState.Disconnected, null);
            throw;
        }
        catch (Exception ex)
        {
            await CleanupAsync().ConfigureAwait(false);
            var message = ex is SshConnectFailedException or InvalidOperationException
                ? ex.Message
                : SshClientFactory.Describe(ex, Session);
            AppLog.Warn($"Connexion SSH échouée ({Session.Name}).", ex);
            SetState(ConnectionState.Failed, message);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (State is ConnectionState.Disconnected or ConnectionState.Failed && _handle is null)
            {
                return;
            }

            _disconnectRequested = true;
            SetState(ConnectionState.Disconnecting, null);
            await CleanupAsync().ConfigureAwait(false);
            SetState(ConnectionState.Disconnected, null);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
    {
        var shell = _shell;
        if (shell is null || State != ConnectionState.Connected)
        {
            return;
        }

        try
        {
            await shell.WriteAsync(data, ct).ConfigureAwait(false);
            await shell.FlushAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ObjectDisposedException or SshException or IOException)
        {
            OnConnectionLost(ex);
        }
    }

    public void Resize(int columns, int rows, int widthPx, int heightPx)
    {
        if (columns < 1 || rows < 1)
        {
            return;
        }

        _cols = columns;
        _rows = rows;
        _widthPx = Math.Max(0, widthPx);
        _heightPx = Math.Max(0, heightPx);
        try
        {
            _shell?.ChangeWindowSize((uint)_cols, (uint)_rows, (uint)_widthPx, (uint)_heightPx);
        }
        catch (Exception ex) when (ex is ObjectDisposedException or SshException or InvalidOperationException)
        {
            AppLog.Warn("Redimensionnement du terminal SSH impossible.", ex);
        }
    }

    public async Task<ISftpSession> OpenSftpAsync(CancellationToken ct = default)
    {
        var handle = _handle;
        if (handle is null || State != ConnectionState.Connected)
        {
            throw new InvalidOperationException("La connexion SSH n'est pas établie : impossible d'ouvrir SFTP.");
        }

        var sftp = await SshClientFactory.OpenSftpClientAsync(handle, Session, ct).ConfigureAwait(false);

        SftpSession? session = null;
        session = new SftpSession(sftp, Session.Name, () => { lock (_sftpSessions) _sftpSessions.Remove(session!); });
        lock (_sftpSessions) _sftpSessions.Add(session);
        return session;
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
        _gate.Dispose();
    }

    private async Task ConnectCoreAsync(CancellationToken ct)
    {
        if (Session.JumpHostChain.Count == 0)
        {
            var err = await TcpReachability.CheckAsync(Session.Host, Session.Port, TcpReachability.DefaultTimeout, ct).ConfigureAwait(false);
            if (err is not null)
            {
                throw new SshConnectFailedException(err);
            }
        }

        _lease = await context.Tunnels.OpenJumpChainAsync(
            Session.JumpHostChain, Session.Host, Session.Port, ConnectionId, Session.Name, context, ct).ConfigureAwait(false);
        _handle = await SshClientFactory.ConnectHandleAsync(Session, _lease.LocalHost, _lease.LocalPort, context, ct).ConfigureAwait(false);
        var client = _handle.Client;
        ServerVersion = client.ConnectionInfo.ServerVersion;
        client.ErrorOccurred += (_, e) => OnConnectionLost(e.Exception);
        var term = string.IsNullOrWhiteSpace(Session.SshTerminalType) ? "xterm-256color" : Session.SshTerminalType;
        _shell = client.CreateShellStream(term, (uint)_cols, (uint)_rows, (uint)_widthPx, (uint)_heightPx, 8192);
        _readCts = new CancellationTokenSource();
        StartReadLoop(_shell, _readCts.Token);
        SetState(ConnectionState.Connected, null);
        foreach (var definition in Session.Tunnels.Where(t => t.AutoStart))
        {
            try
            {
                await StartTunnelAsync(definition, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                AppLog.Warn($"Tunnel automatique non démarré ({Session.Name}).", ex);
            }
        }
    }

    public async Task<ActiveTunnel> StartTunnelAsync(TunnelDefinition definition, CancellationToken ct)
    {
        var client = _handle?.Client;
        if (client is null || State != ConnectionState.Connected)
        {
            throw new InvalidOperationException("La connexion SSH n'est pas établie : impossible de démarrer le tunnel.");
        }

        var tunnel = await context.Tunnels.StartTunnelAsync(client, definition, ConnectionId, Session.Name, ct).ConfigureAwait(false);
        lock (_sessionTunnels)
        {
            _sessionTunnels.Add(tunnel);
        }

        return tunnel;
    }

    private void StartReadLoop(ShellStream shell, CancellationToken token) =>
        ShellPump.Start(shell, token, data => DataReceived?.Invoke(this, new TerminalDataEventArgs(data)), OnConnectionLost);
    private void OnConnectionLost(Exception? error)
    {
        if (_disconnectRequested || State != ConnectionState.Connected)
        {
            return;
        }

        var failed = error is not null;
        var message = failed ? "Connexion SSH perdue : " + error!.Message : "Session fermée par le serveur.";
        SetState(failed ? ConnectionState.Failed : ConnectionState.Disconnected, message);
        _ = Task.Run(async () =>
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                await CleanupAsync().ConfigureAwait(false);
            }
            finally
            {
                _gate.Release();
            }
        });
    }

    private async Task CleanupAsync()
    {
        _readCts?.Cancel();
        _readCts = null;
        ISftpSession[] sftp;
        lock (_sftpSessions)
        {
            sftp = [.. _sftpSessions];
        }

        foreach (var session in sftp)
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }

        try { await context.Tunnels.StopAllForOwnerAsync(ConnectionId).ConfigureAwait(false); }
        catch (Exception ex) { AppLog.Warn("Arrêt des tunnels de la session : erreur ignorée.", ex); }

        lock (_sessionTunnels) _sessionTunnels.Clear();

        var shell = _shell;
        _shell = null;
        var handle = _handle;
        _handle = null;
        await Task.Run(() =>
        {
            DisposeQuietly(shell);
            handle?.Dispose();
        }).ConfigureAwait(false);
        if (_lease is not null)
        {
            await _lease.DisposeAsync().ConfigureAwait(false);
            _lease = null;
        }
    }

    private static void DisposeQuietly(IDisposable? d)
    {
        try { d?.Dispose(); }
        catch (Exception ex) { AppLog.Warn("Fermeture du shell SSH : erreur ignorée.", ex); }
    }

    private void SetState(ConnectionState newState, string? message)
    {
        var old = State;
        State = newState;
        LastError = newState == ConnectionState.Failed ? message : null;
        if (old != newState || message is not null)
        {
            StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(old, newState, message));
        }
    }
}
