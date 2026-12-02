using System.ComponentModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MremoteLP.App.Composition;
using MremoteLP.App.Services;
using MremoteLP.Core.Security;
using MremoteLP.Protocols;

namespace MremoteLP.App.ViewModels.Shell;

/// <summary>Barre d'état : état de l'onglet actif, latence, tunnels actifs, protection.</summary>
public sealed partial class StatusBarViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly ITabService _tabs;
    private readonly IMasterPasswordService _master;
    private readonly ITunnelManager _tunnels;
    private ISessionTab? _tracked;

    [ObservableProperty]
    private string _connectionText = "Aucune connexion";

    [ObservableProperty]
    private ConnectionState? _state;

    [ObservableProperty]
    private string? _latencyText;

    [ObservableProperty]
    private int _tunnelCount;

    [ObservableProperty]
    private string _protectionText = "";

    public StatusBarViewModel(AppHost host)
    {
        _host = host;
        _tabs = host.Get<ITabService>();
        _master = host.Get<IMasterPasswordService>();
        _tunnels = host.Get<ITunnelManager>();
        _tabs.ActiveTabChanged += (_, _) => OnUi(Track);
        _tunnels.TunnelsChanged += (_, _) => OnUi(RefreshTunnels);
        _master.StateChanged += (_, _) => OnUi(RefreshProtection);
        Track();
        RefreshTunnels();
        RefreshProtection();
    }

    public string TunnelText => TunnelCount == 0 ? "Aucun tunnel" : $"Tunnels actifs : {TunnelCount}";

    partial void OnTunnelCountChanged(int value) => OnPropertyChanged(nameof(TunnelText));

    private static void OnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.InvokeAsync(action);
        }
    }

    private void Track()
    {
        if (_tracked is not null)
        {
            _tracked.PropertyChanged -= OnTabChanged;
        }

        _tracked = _tabs.ActiveTab;
        if (_tracked is not null)
        {
            _tracked.PropertyChanged += OnTabChanged;
        }

        RefreshTab();
    }

    private void OnTabChanged(object? sender, PropertyChangedEventArgs e) => OnUi(RefreshTab);

    private void RefreshTab()
    {
        if (_tracked is null)
        {
            ConnectionText = "Aucune connexion";
            State = null;
            LatencyText = null;
            return;
        }

        State = _tracked.Protocol is null ? null : _tracked.State;
        ConnectionText = string.IsNullOrEmpty(_tracked.StatusText) ? _tracked.Title : $"{_tracked.Title} — {_tracked.StatusText}";
        LatencyText = _tracked.Latency is { } l ? $"{Math.Max(1, (int)l.TotalMilliseconds)} ms" : null;
    }

    private void RefreshTunnels() => TunnelCount = _tunnels.ActiveTunnels.Count(t => !t.IsJumpHop);

    private void RefreshProtection() => ProtectionText = _master.StatusLabel;

    [RelayCommand]
    private void ShowTunnels() => _host.Get<IToolsService>().ShowTunnels();

    [RelayCommand]
    private void ShowSecurity() => _host.Get<IToolsService>().ShowSettings("security");
}
