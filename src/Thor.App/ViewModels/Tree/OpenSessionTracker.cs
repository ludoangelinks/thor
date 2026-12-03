using System.ComponentModel;
using System.Windows;
using Thor.App.Services;
using Thor.Core.Model;
using Thor.Protocols;

namespace Thor.App.ViewModels.Tree;

/// <summary>Reporte dans l'arbre les sessions qui ont un onglet ouvert (état de connexion) et leur nombre par dossier.</summary>
internal sealed class OpenSessionTracker
{
    private readonly ITabService _tabs;
    private readonly SessionTreeViewModel _tree;
    private readonly List<ISessionTab> _watched = [];

    public OpenSessionTracker(ITabService tabs, SessionTreeViewModel tree)
    {
        _tabs = tabs;
        _tree = tree;
        tabs.TabsChanged += (_, _) => OnUiThread(Resubscribe);
        tree.Rebuilt += Apply;
        Resubscribe();
    }

    private void Resubscribe()
    {
        foreach (var tab in _watched)
        {
            tab.PropertyChanged -= OnTabChanged;
        }

        _watched.Clear();
        _watched.AddRange(_tabs.Tabs.Where(t => t.SessionId is not null));
        foreach (var tab in _watched)
        {
            tab.PropertyChanged += OnTabChanged;
        }

        Apply();
    }

    private void OnTabChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ISessionTab.State) or null)
        {
            OnUiThread(Apply);
        }
    }

    private void Apply()
    {
        var states = _watched
            .GroupBy(t => t.SessionId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(t => t.State).MaxBy(Rank));

        foreach (var node in _tree.AllNodes)
        {
            node.OpenCount = 0;
        }

        foreach (var node in _tree.AllNodes.Where(n => n.Node is SessionNode))
        {
            node.TabState = states.TryGetValue(node.Node.Id, out var state) ? state : null;
            if (node.IsOpen)
            {
                for (var parent = node.Parent; parent is not null; parent = parent.Parent)
                {
                    parent.OpenCount++;
                }
            }
        }
    }

    private static int Rank(ConnectionState state) => state switch
    {
        ConnectionState.Connected => 4,
        ConnectionState.Connecting => 3,
        ConnectionState.Disconnecting => 2,
        ConnectionState.Failed => 1,
        _ => 0,
    };

    private static void OnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return;
        }

        dispatcher.InvokeAsync(action);
    }
}
