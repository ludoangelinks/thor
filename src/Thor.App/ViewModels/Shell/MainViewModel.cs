using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thor.App.Composition;
using Thor.App.Services;
using Thor.App.ViewModels.Configuration;
using Thor.App.ViewModels.Tree;
using Thor.Core.Persistence;

namespace Thor.App.ViewModels.Shell;

/// <summary>Modèle de la fenêtre principale : arbre, panneau Configuration, connexion rapide et commandes de menu.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly AppHost _host;

    [ObservableProperty]
    private bool _isTreeCollapsed;

    [ObservableProperty]
    private bool _isConfigurationVisible;

    public MainViewModel(AppHost host)
    {
        _host = host;
        Tree = new SessionTreeViewModel(host);
        Configuration = new ConfigurationPanelViewModel(host, Tree);
        QuickConnect = new QuickConnectViewModel(host);
        _isTreeCollapsed = host.Get<IAppSettingsStore>().Current.TreePaneCollapsed;
        _isConfigurationVisible = host.Get<IAppSettingsStore>().Current.ConfigurationPaneVisible;
    }

    public SessionTreeViewModel Tree { get; }

    public ConfigurationPanelViewModel Configuration { get; }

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
    private void ToggleConfigurationPane() => IsConfigurationVisible = !IsConfigurationVisible;

    [RelayCommand]
    private void NextTab() => Tabs.ActivateNext();

    [RelayCommand]
    private void PreviousTab() => Tabs.ActivateNext(true);

    [RelayCommand]
    private Task CloseTab() => Tabs.CloseActiveAsync();

    [RelayCommand]
    private Task ReopenTab() => Tabs.ReopenLastClosedAsync();
}
