using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using Thor.App.Composition;
using Thor.App.ViewModels.Tabs;
using Thor.App.Views.Tabs;
using Thor.Core.Inheritance;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Persistence;
using Thor.Core.QuickConnect;
using Thor.Protocols;

namespace Thor.App.Services.Tabs;

/// <summary>Gestion des onglets (toutes fenêtres) : ouverture, fermeture, détachement, latence.</summary>
public sealed class TabService : ITabService
{
    private readonly AppHost _host;
    private readonly ConnectionContextBuilder _builder;
    private readonly ClosedTabStack _closed = new();
    private readonly Dictionary<SessionTabViewModel, DetachedTabWindow> _detached = [];
    private readonly HashSet<Guid> _closing = [];
    private readonly DispatcherTimer _latencyTimer;
    private SessionTabViewModel? _active;
    private bool _probing;

    public TabService(AppHost host)
    {
        _host = host;
        _builder = new ConnectionContextBuilder(host);
        HostView = new TabHostView(this);
        _latencyTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _latencyTimer.Tick += async (_, _) => await ProbeActiveAsync();
        _latencyTimer.Start();
    }

    public ObservableCollection<SessionTabViewModel> Items { get; } = [];

    public FrameworkElement HostView { get; }

    public IReadOnlyList<ISessionTab> Tabs => [.. Items, .. _detached.Keys];

    public ISessionTab? ActiveTab => _active;

    public event EventHandler? TabsChanged;

    public event EventHandler? ActiveTabChanged;

    public async Task<ISessionTab?> OpenAsync(SessionNode session, CancellationToken ct = default)
    {
        // un double-clic de trop ne rouvre pas la session : une 2e connexion RDP au même serveur expulse la 1re et
        // peut figer le contrôle RDP ; un onglet encore en connexion est simplement réaffiché
        var existing = Tabs.OfType<SessionTabViewModel>()
            .FirstOrDefault(t => t.SessionId == session.Id && (t.Protocol == ProtocolKind.Rdp || t.IsConnecting));
        if (existing is not null)
        {
            Activate(existing);
            return existing;
        }

        return await OpenNewAsync(session);
    }

    private async Task<ISessionTab?> OpenNewAsync(SessionNode session)
    {
        var resolved = _host.Get<IInheritanceResolver>().Resolve(session);
        var tab = await TryCreateAsync(resolved, session.Id, null);
        if (tab is not null)
        {
            session.LastConnectedUtc = DateTimeOffset.UtcNow;
        }

        return tab;
    }

    public async Task<ISessionTab?> OpenAdHocAsync(QuickConnectRequest request, CancellationToken ct = default) =>
        await TryCreateAsync(_host.Get<IInheritanceResolver>().ResolveAdHoc(request), null, request);

    private async Task<SessionTabViewModel?> TryCreateAsync(ResolvedSession resolved, Guid? sessionId, QuickConnectRequest? adHoc)
    {
        try
        {
            var tab = _builder.CreateTab(resolved, sessionId, adHoc);
            if (tab is null)
            {
                await _host.Get<IDialogService>().AlertAsync("Protocole non pris en charge", "Ce type de connexion n'est pas disponible dans cette version.", DialogSeverity.Warning);
                return null;
            }

            AddAndActivate(tab);
            return tab;
        }
        catch (Exception ex)
        {
            AppLog.Error("Création d'onglet impossible", ex);
            await _host.Get<IDialogService>().AlertAsync("Connexion impossible", "Impossible d'ouvrir l'onglet : " + ex.Message, DialogSeverity.Error);
            return null;
        }
    }

    public ISessionTab OpenToolTab(string title, FrameworkElement content, string? colorHex = null, Func<ValueTask>? onClosed = null)
    {
        var tab = new ToolTabViewModel(title, content, colorHex, onClosed);
        AddAndActivate(tab);
        return tab;
    }

    /// <summary>Ouvre un popup Web (NewWindowRequested) dans un nouvel onglet, même environnement.</summary>
    public void OpenWebPopup(WebTabViewModel owner, Uri uri, PendingWebPopup? pending = null) =>
        AddAndActivate(WebTabViewModel.CreatePopup(owner, uri, pending));

    private void AddAndActivate(SessionTabViewModel tab)
    {
        Items.Add(tab);
        TabsChanged?.Invoke(this, EventArgs.Empty);
        Activate(tab);
    }

    public void Activate(ISessionTab tab)
    {
        if (tab is not SessionTabViewModel vm)
        {
            return;
        }

        if (_detached.TryGetValue(vm, out var window))
        {
            window.Activate();
            return;
        }

        if (!Items.Contains(vm))
        {
            return;
        }

        foreach (var item in Items)
        {
            item.IsActive = ReferenceEquals(item, vm);
        }

        if (!ReferenceEquals(_active, vm))
        {
            _active = vm;
            ActiveTabChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ActivateNext(bool backwards = false)
    {
        if (Items.Count == 0)
        {
            return;
        }

        var index = _active is null ? 0 : Items.IndexOf(_active);
        index = (index + (backwards ? -1 : 1) + Items.Count) % Items.Count;
        Activate(Items[index]);
    }

    public Task CloseAsync(ISessionTab tab) => tab is SessionTabViewModel vm ? CloseCoreAsync(vm, push: true) : Task.CompletedTask;

    public Task CloseActiveAsync() => _active is null ? Task.CompletedTask : CloseCoreAsync(_active, push: true);

    private async Task CloseCoreAsync(SessionTabViewModel tab, bool push)
    {
        if (!_closing.Add(tab.TabId))
        {
            return;
        }

        try
        {
            if (push && tab.Resolved is not null && !(tab is WebTabViewModel { IsPopup: true }) && (tab.SessionId is not null || tab.AdHocRequest is not null))
            {
                _closed.Push(new ClosedTabInfo(tab.SessionId, tab.AdHocRequest));
            }

            if (tab is WebTabViewModel { Pending: { } pending } web)
            {
                web.Pending = null;
                pending.Abandon();
            }

            var index = Items.IndexOf(tab);
            Items.Remove(tab);
            _detached.TryGetValue(tab, out var window);
            window?.Hide();
            if (ReferenceEquals(_active, tab))
            {
                _active = null;
                if (Items.Count > 0)
                {
                    Activate(Items[Math.Clamp(index, 0, Items.Count - 1)]);
                }
                else
                {
                    ActiveTabChanged?.Invoke(this, EventArgs.Empty);
                }
            }

            TabsChanged?.Invoke(this, EventArgs.Empty);

            // l'onglet disparaît d'abord ; la déconnexion (lente pour RDP) se fait une fois l'écran redessiné
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            await tab.CloseAsync();
            if (_detached.Remove(tab, out var detached))
            {
                try { detached.Close(); } catch (InvalidOperationException) { /* déjà fermée */ }
            }
        }
        finally
        {
            _closing.Remove(tab.TabId);
        }
    }

    public async Task<ISessionTab?> ReopenLastClosedAsync()
    {
        if (!_closed.TryPop(out var info) || info is null)
        {
            return null;
        }

        return await OpenInfoAsync(info.SessionId, info.Request);
    }

    private async Task<ISessionTab?> OpenInfoAsync(Guid? sessionId, QuickConnectRequest? request)
    {
        if (sessionId is { } id && _host.Get<ISessionStore>().Document.FindSession(id) is { } node)
        {
            return await OpenNewAsync(node);
        }

        return request is null ? null : await OpenAdHocAsync(request);
    }

    /// <summary>Duplique un onglet en rouvrant la même session.</summary>
    public async Task DuplicateAsync(ISessionTab tab)
    {
        if (tab is SessionTabViewModel vm && !vm.IsTool && !(vm is WebTabViewModel { IsPopup: true }))
        {
            await OpenInfoAsync(vm.SessionId, vm.AdHocRequest);
        }
    }

    public Task OpenSftpAsync(ISessionTab tab) =>
        _host.TryGet<IToolsService>(out var tools) ? tools.OpenSftpAsync(tab) : Task.CompletedTask;

    public async Task DetachAsync(ISessionTab tab)
    {
        if (tab is not SessionTabViewModel vm || vm.IsTool || _detached.ContainsKey(vm) || vm is WebTabViewModel { IsPopup: true })
        {
            return;
        }

        if (vm is RdpTabViewModel)
        {
            var ok = await _host.Get<IDialogService>().ConfirmAsync(
                "Détacher l'onglet RDP",
                "La session RDP sera déconnectée puis reconnectée dans une nouvelle fenêtre. Continuer ?",
                "Détacher");
            if (!ok)
            {
                return;
            }

            var replacement = _builder.CreateTab(vm.Resolved!, vm.SessionId, vm.AdHocRequest);
            await CloseCoreAsync(vm, push: false);
            if (replacement is not null)
            {
                ShowDetached(replacement);
            }

            return;
        }

        Items.Remove(vm);
        if (ReferenceEquals(_active, vm))
        {
            _active = null;
            if (Items.Count > 0)
            {
                Activate(Items[^1]);
            }
            else
            {
                ActiveTabChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        ShowDetached(vm);
    }

    private void ShowDetached(SessionTabViewModel vm)
    {
        var window = new DetachedTabWindow(this, vm);
        _detached[vm] = window;
        vm.IsActive = true;
        window.Show();
        TabsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RestoreAsync(IEnumerable<Guid> sessionIds, CancellationToken ct = default)
    {
        var store = _host.Get<ISessionStore>();
        foreach (var id in sessionIds)
        {
            if (store.Document.FindSession(id) is { } node)
            {
                await OpenAsync(node, ct);
            }
        }
    }

    public IReadOnlyList<Guid> GetOpenSessionIds() =>
        [.. Tabs.OfType<SessionTabViewModel>().Where(t => t.SessionId is not null).Select(t => t.SessionId!.Value).Distinct()];

    public async Task CloseAllAsync(TimeSpan timeout)
    {
        _latencyTimer.Stop();
        var all = Tabs.OfType<SessionTabViewModel>().ToList();
        try
        {
            await Task.WhenAll(all.Select(t => CloseCoreAsync(t, push: false))).WaitAsync(timeout);
        }
        catch (TimeoutException)
        {
            AppLog.Warn("Fermeture des onglets : délai dépassé");
        }
    }

    /// <summary>Masque/affiche les hôtes RDP natifs (airspace) pendant un overlay WPF.</summary>
    public void SetOverlayActive(bool active)
    {
        foreach (var rdp in Tabs.OfType<RdpTabViewModel>())
        {
            rdp.HostHidden = active;
        }
    }

    private async Task ProbeActiveAsync()
    {
        if (_probing || _active is not { Resolved: { } resolved } tab || tab.State != ConnectionState.Connected
            || !_host.TryGet<ILatencyProbe>(out var probe))
        {
            return;
        }

        _probing = true;
        try
        {
            // SSH : jamais de connexion TCP de mesure, les routeurs journalisent chaque ouverture (toutes les 10 s)
            tab.Latency = await probe.MeasureAsync(resolved.Host, resolved.Port, allowTcp: resolved.Protocol != ProtocolKind.Ssh);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Sondage de latence en échec", ex);
        }
        finally
        {
            _probing = false;
        }
    }
}
