using System.ComponentModel;
using System.Windows;
using MremoteLP.App.Composition;
using MremoteLP.App.Services;
using MremoteLP.App.Services.Shell;
using MremoteLP.App.ViewModels.Shell;
using MremoteLP.App.Views.Tree;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Persistence;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Shell;

/// <summary>Fenêtre principale : arbre à gauche, onglets au centre, barre de connexion rapide en haut, barre d'état en bas.</summary>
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
        StatusHost.Content = new StatusBarView(viewModel.StatusBar);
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
        };
        Splitter.DragCompleted += (_, _) =>
        {
            _treeWidth = Math.Max(120, TreeColumn.ActualWidth);
            TreeColumn.Width = new GridLength(_treeWidth);
        };
        ApplyTreeLayout();
    }

    private double _treeWidth = 280;

    private void ApplySettings(AppSettings settings)
    {
        _treeWidth = Math.Max(120, settings.TreePaneWidth);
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
            TreeHost.Visibility = Visibility.Collapsed;
        }
        else
        {
            TreeColumn.Width = new GridLength(_treeWidth);
            SplitterColumn.Width = new GridLength(8);
            Splitter.Visibility = Visibility.Visible;
            TreeHost.Visibility = Visibility.Visible;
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
            settings.TreePaneCollapsed = _viewModel.IsTreeCollapsed;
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
