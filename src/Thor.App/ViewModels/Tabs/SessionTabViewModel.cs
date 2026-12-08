using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Thor.App.Services;
using Thor.Core.Inheritance;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.QuickConnect;
using Thor.Protocols;

namespace Thor.App.ViewModels.Tabs;

/// <summary>Base d'un onglet : état de connexion, couleur, latence, reconnexion.</summary>
public abstract partial class SessionTabViewModel : ObservableObject, ISessionTab
{
    private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;
    private readonly CancellationTokenSource _cts = new();
    private CancellationTokenSource? _connectCts;
    private bool _started;
    private bool _attempted;
    private int _closed;

    [ObservableProperty]
    private string _title;

    [ObservableProperty]
    private string? _colorHex;

    [ObservableProperty]
    private ConnectionState _state = ConnectionState.Disconnected;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private TimeSpan? _latency;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _showReconnect;

    protected SessionTabViewModel(
        string title,
        ResolvedSession? resolved,
        IProtocolConnection? connection,
        Guid? sessionId,
        QuickConnectRequest? adHoc,
        string? colorHex = null)
    {
        _title = title;
        Resolved = resolved;
        Connection = connection;
        SessionId = sessionId;
        AdHocRequest = adHoc;
        _colorHex = colorHex ?? resolved?.Color;
        if (connection is not null)
        {
            connection.StateChanged += OnConnectionStateChanged;
        }
    }

    public Guid TabId { get; } = Guid.NewGuid();

    public Guid? SessionId { get; }

    public QuickConnectRequest? AdHocRequest { get; }

    public ResolvedSession? Resolved { get; }

    public ProtocolKind? Protocol => Resolved?.Protocol;

    public bool IsTool => Resolved is null;

    public IProtocolConnection? Connection { get; }

    public string? LatencyText => Latency is { } l ? $"{Math.Max(1, (int)l.TotalMilliseconds)} ms" : null;

    protected CancellationToken Token => _cts.Token;

    /// <summary>Levée sur le thread UI quand l'onglet est fermé.</summary>
    public event EventHandler? Closed;

    /// <summary>Demande à la vue de donner le focus clavier à son contenu (RDP, page web).</summary>
    public event EventHandler? ContentFocusRequested;

    public void RequestContentFocus() => ContentFocusRequested?.Invoke(this, EventArgs.Empty);

    public bool IsConnecting => State == ConnectionState.Connecting;

    /// <summary>Nom annoncé par les lecteurs d'écran pour l'onglet.</summary>
    public override string ToString() => Title;

    partial void OnStateChanged(ConnectionState value) => OnPropertyChanged(nameof(IsConnecting));

    partial void OnLatencyChanged(TimeSpan? value) => OnPropertyChanged(nameof(LatencyText));

    /// <summary>Lance la première connexion (appelé quand la vue est prête). Idempotent.</summary>
    public Task StartAsync()
    {
        if (_started || Connection is null)
        {
            return Task.CompletedTask;
        }

        _started = true;
        return RunConnectAsync(reconnect: false);
    }

    /// <summary>Autorise un nouveau démarrage (déplacement de la vue vers une autre fenêtre).</summary>
    public void ResetStarted() => _started = false;

    public async Task ReconnectAsync(CancellationToken ct = default)
    {
        if (Connection is null)
        {
            return;
        }

        _started = true;
        await RunConnectAsync(reconnect: true).ConfigureAwait(true);
    }

    protected virtual Task BeforeConnectAsync(bool reconnect) => Task.CompletedTask;

    protected virtual Task ConnectCoreAsync() => Connection!.ConnectAsync(_connectCts?.Token ?? Token);

    /// <summary>Annule la tentative de connexion en cours (délai SSH jusqu'à 120 s).</summary>
    public void CancelConnect() => _connectCts?.Cancel();

    private async Task RunConnectAsync(bool reconnect)
    {
        _connectCts?.Dispose();
        _connectCts = CancellationTokenSource.CreateLinkedTokenSource(Token);
        try
        {
            if (reconnect && Connection!.State != ConnectionState.Disconnected)
            {
                await Connection.DisconnectAsync().ConfigureAwait(true);
            }

            await BeforeConnectAsync(reconnect).ConfigureAwait(true);
            await ConnectCoreAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // fermeture de l'onglet ou annulation par l'utilisateur
            if (!Token.IsCancellationRequested)
            {
                ApplyState(ConnectionState.Disconnected, "connexion annulée");
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Échec de connexion de l'onglet « " + Title + " »", ex);
            ApplyState(ConnectionState.Failed, Connection?.LastError ?? ex.Message);
        }
    }

    private void OnConnectionStateChanged(object? sender, ConnectionStateChangedEventArgs e)
    {
        if (_dispatcher.CheckAccess())
        {
            ApplyState(e.NewState, e.Message);
        }
        else
        {
            _dispatcher.BeginInvoke(() => ApplyState(e.NewState, e.Message));
        }
    }

    protected virtual void ApplyState(ConnectionState state, string? message)
    {
        if (state == ConnectionState.Connecting)
        {
            _attempted = true;
        }

        State = state;
        StatusText = state switch
        {
            ConnectionState.Connecting => "Connexion en cours…",
            ConnectionState.Connected => "Connecté",
            ConnectionState.Disconnecting => "Déconnexion…",
            ConnectionState.Failed => "Échec : " + (message ?? Connection?.LastError ?? "erreur inconnue"),
            _ => string.IsNullOrEmpty(message) ? "Déconnecté" : "Déconnecté : " + message,
        };
        ShowReconnect = state == ConnectionState.Failed || (state == ConnectionState.Disconnected && _attempted);
        if (state != ConnectionState.Connected)
        {
            Latency = null;
        }
    }

    public async Task CloseAsync()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1)
        {
            return;
        }

        try
        {
            await _cts.CancelAsync().ConfigureAwait(true);
            await DisposeCoreAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Fermeture de l'onglet « " + Title + " » incomplète", ex);
        }

        Closed?.Invoke(this, EventArgs.Empty);
    }

    protected virtual async ValueTask DisposeCoreAsync()
    {
        if (Connection is { } c)
        {
            c.StateChanged -= OnConnectionStateChanged;
            await c.DisposeAsync().ConfigureAwait(true);
        }
    }
}
