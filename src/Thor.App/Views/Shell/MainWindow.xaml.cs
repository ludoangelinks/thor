using System.ComponentModel;
using System.Windows;
using Thor.App.Composition;
using Thor.App.Services;
using Thor.App.Services.Shell;
using Thor.App.ViewModels.Shell;
using Thor.App.Views.Configuration;
using Thor.App.Views.Tree;
using Thor.Core.Logging;
using Thor.Core.Persistence;
using Wpf.Ui.Controls;

namespace Thor.App.Views.Shell;

/// <summary>Fenêtre principale : arbre à gauche, onglets au centre, barre de connexion rapide en haut, panneau Configuration sous l'arbre.</summary>
public partial class MainWindow : FluentWindow
{
    private readonly AppHost _host;
    private readonly MainViewModel _viewModel;
    private readonly SessionTreeView _treeView;
    private readonly QuickConnectBar _quickBar;
    private bool _closing;
    private bool _closed;

    public MainWindow(AppHost host, MainViewModel viewModel)
    {
        InitializeComponent();
        _host = host;
        _viewModel = viewModel;
        DataContext = viewModel;

        _treeView = new SessionTreeView(viewModel.Tree);
        _quickBar = new QuickConnectBar(viewModel.QuickConnect);
        TreeHost.Content = _treeView;
        QuickHost.Content = _quickBar;
        ConfigHost.Content = new ConfigurationPanelView(viewModel.Configuration);
        TabHost.Content = host.Get<ITabService>().HostView;

        var shell = host.Get<ShellCommands>();
        shell.Main = viewModel;
        shell.FocusQuickConnectRequested += () => _quickBar.FocusInput();

        ApplySettings(host.Get<IAppSettingsStore>().Current);
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsTreeCollapsed))
            {
                ApplyTreeLayout();
            }
            else if (e.PropertyName == nameof(MainViewModel.IsConfigurationVisible))
            {
                ApplyConfigurationLayout();
            }
        };
        Splitter.DragCompleted += (_, _) =>
        {
            _treeWidth = Math.Max(120, TreeColumn.ActualWidth);
            TreeColumn.Width = new GridLength(_treeWidth);
        };
        ConfigSplitter.DragCompleted += (_, _) => _configHeight = Math.Max(80, ConfigRow.ActualHeight);
        ApplyTreeLayout();
        ApplyConfigurationLayout();
    }

    private double _treeWidth = 280;

    private double _configHeight = 340;

    private void ApplyConfigurationLayout()
    {
        var visible = _viewModel.IsConfigurationVisible;
        ConfigRow.Height = new GridLength(visible ? _configHeight : 0);
        ConfigSplitRow.Height = new GridLength(visible ? 8 : 0);
        ConfigSplitter.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        ConfigHost.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplySettings(AppSettings settings)
    {
        _treeWidth = Math.Max(120, settings.TreePaneWidth);
        _configHeight = Math.Max(80, settings.ConfigurationPaneHeight);
        if (settings.Window is { } w && w.Width >= 400 && w.Height >= 300
            && w.Left < SystemParameters.VirtualScreenWidth - 50 && w.Top < SystemParameters.VirtualScreenHeight - 50
            && w.Left + w.Width > 50 && w.Top + w.Height > 50)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = w.Left;
            Top = w.Top;
            Width = w.Width;
            Height = w.Height;
            if (w.IsMaximized)
            {
                WindowState = WindowState.Maximized;
            }
        }
    }

    private void ApplyTreeLayout()
    {
        if (_viewModel.IsTreeCollapsed)
        {
            TreeColumn.Width = new GridLength(0);
            SplitterColumn.Width = new GridLength(0);
            Splitter.Visibility = Visibility.Collapsed;
            LeftPane.Visibility = Visibility.Collapsed;
        }
        else
        {
            TreeColumn.Width = new GridLength(_treeWidth);
            SplitterColumn.Width = new GridLength(8);
            Splitter.Visibility = Visibility.Visible;
            LeftPane.Visibility = Visibility.Visible;
        }
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        if (_closed)
        {
            base.OnClosing(e);
            return;
        }

        e.Cancel = true;
        if (_closing)
        {
            return;
        }

        _closing = true;
        try
        {
            var tabs = _host.Get<ITabService>();
            var store = _host.Get<IAppSettingsStore>();
            var settings = store.Current;
            settings.LastOpenSessionIds = [.. tabs.GetOpenSessionIds()];
            await _viewModel.Configuration.FlushAsync();
            settings.TreePaneCollapsed = _viewModel.IsTreeCollapsed;
            settings.ConfigurationPaneVisible = _viewModel.IsConfigurationVisible;
            settings.ConfigurationPaneHeight = _viewModel.IsConfigurationVisible ? Math.Max(80, ConfigRow.ActualHeight) : _configHeight;
            settings.TreePaneWidth = _viewModel.IsTreeCollapsed ? _treeWidth : TreeColumn.Width.Value;
            var bounds = WindowState == WindowState.Maximized ? RestoreBounds : new Rect(Left, Top, Width, Height);
            settings.Window = new WindowPlacementSettings(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized);
            await store.SaveAsync();
            await tabs.CloseAllAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex)
        {
            AppLog.Error("Erreur à la fermeture", ex);
        }

        _closed = true;
        Application.Current.Shutdown();
    }
}
