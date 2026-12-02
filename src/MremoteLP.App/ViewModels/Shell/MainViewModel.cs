using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MremoteLP.App.Composition;
using MremoteLP.App.Services;
using MremoteLP.App.ViewModels.Tree;
using MremoteLP.Core.Persistence;

namespace MremoteLP.App.ViewModels.Shell;

/// <summary>Modèle de la fenêtre principale : arbre, barre d'état, connexion rapide et commandes de menu.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly AppHost _host;

    [ObservableProperty]
    private bool _isTreeCollapsed;

    public MainViewModel(AppHost host)
    {
        _host = host;
        Tree = new SessionTreeViewModel(host);
        StatusBar = new StatusBarViewModel(host);
        QuickConnect = new QuickConnectViewModel(host);
        _isTreeCollapsed = host.Get<IAppSettingsStore>().Current.TreePaneCollapsed;
    }

    public SessionTreeViewModel Tree { get; }

    public StatusBarViewModel StatusBar { get; }

    public QuickConnectViewModel QuickConnect { get; }

    private IShellCommands Shell => _host.Get<IShellCommands>();

    private ITabService Tabs => _host.Get<ITabService>();

    public void ToggleTree() => IsTreeCollapsed = !IsTreeCollapsed;

    public void ShowTree() => IsTreeCollapsed = false;

    [RelayCommand]
    private Task NewSession() => Tree.NewSessionAsync();

    [RelayCommand]
    private Task NewFolder() => Tree.NewFolderAsync();

    [RelayCommand]
    private Task Import() => _host.Get<IToolsService>().ShowImportAsync(Tree.TargetFolder());

    [RelayCommand]
    private void Settings() => _host.Get<IToolsService>().ShowSettings();

    [RelayCommand]
    private void Tunnels() => _host.Get<IToolsService>().ShowTunnels();

    [RelayCommand]
    private void OpenPalette() => Shell.OpenCommandPalette();

    [RelayCommand]
    private void FocusQuick() => Shell.FocusQuickConnect();

    [RelayCommand]
    private void ToggleTreePane() => ToggleTree();

    [RelayCommand]
    private void NextTab() => Tabs.ActivateNext();

    [RelayCommand]
    private void PreviousTab() => Tabs.ActivateNext(true);

    [RelayCommand]
    private Task CloseTab() => Tabs.CloseActiveAsync();

    [RelayCommand]
    private Task ReopenTab() => Tabs.ReopenLastClosedAsync();
}
