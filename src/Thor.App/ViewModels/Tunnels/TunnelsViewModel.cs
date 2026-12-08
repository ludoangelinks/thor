using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Protocols;

namespace Thor.App.ViewModels.Tunnels;

/// <summary>Ligne de la liste des tunnels actifs.</summary>
public sealed record TunnelRow(ActiveTunnel Tunnel)
{
    public string Session => Tunnel.IsJumpHop ? Tunnel.OwnerName + " (rebond)" : Tunnel.OwnerName;

    /// <summary>Nom annoncé par les lecteurs d'écran (sinon le détail complet de l'enregistrement, identifiants compris).</summary>
    public override string ToString() => $"{Session}, {Type} {Addresses}";

    public string Type => Tunnel.Kind switch
    {
        TunnelKind.Local => "-L",
        TunnelKind.Remote => "-R",
        _ => "-D",
    };

    public string Addresses => Tunnel.Kind == TunnelKind.Dynamic
        ? $"{Tunnel.BindAddress}:{Tunnel.BindPort} (SOCKS)"
        : $"{Tunnel.BindAddress}:{Tunnel.BindPort} → {Tunnel.DestinationHost}:{Tunnel.DestinationPort}";
}

/// <summary>Liste des tunnels actifs, rafraîchie sur l'événement du gestionnaire.</summary>
public sealed partial class TunnelsViewModel : ObservableObject, IDisposable
{
    private readonly ITunnelManager _manager;

    public TunnelsViewModel(ITunnelManager manager)
    {
        _manager = manager;
        _manager.TunnelsChanged += OnTunnelsChanged;
        Reload();
    }

    public ObservableCollection<TunnelRow> Tunnels { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    private TunnelRow? _selected;

    [ObservableProperty]
    private string _summary = string.Empty;

    [RelayCommand(CanExecute = nameof(CanStop))]
    private async Task StopAsync()
    {
        if (Selected is not { } row)
        {
            return;
        }

        try
        {
            await _manager.StopAsync(row.Tunnel.Id);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Arrêt de tunnel impossible", ex);
            Summary = "Arrêt impossible : " + ex.Message;
        }
    }

    private bool CanStop() => Selected is { Tunnel.IsJumpHop: false };

    public void Dispose() => _manager.TunnelsChanged -= OnTunnelsChanged;

    private void OnTunnelsChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Reload();
        }
        else
        {
            dispatcher.BeginInvoke(Reload);
        }
    }

    private void Reload()
    {
        var selectedId = Selected?.Tunnel.Id;
        Tunnels.Clear();
        foreach (var tunnel in _manager.ActiveTunnels)
        {
            Tunnels.Add(new TunnelRow(tunnel));
        }

        Selected = Tunnels.FirstOrDefault(t => t.Tunnel.Id == selectedId);
        Summary = Tunnels.Count == 0 ? "Aucun tunnel actif." : $"{Tunnels.Count} tunnel(s) actif(s)";
    }
}
