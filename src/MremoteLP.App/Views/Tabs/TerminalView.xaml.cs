using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using MremoteLP.App.ViewModels.Sftp;
using MremoteLP.App.Views.Sftp;
using Microsoft.Web.WebView2.Wpf;
using MremoteLP.App.Composition;
using MremoteLP.App.Services;
using MremoteLP.App.Services.Tabs;
using MremoteLP.App.Terminal;
using MremoteLP.App.ViewModels.Tabs;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Persistence;
using MremoteLP.Protocols;

namespace MremoteLP.App.Views.Tabs;

/// <summary>Terminal xterm.js dans un WebView2 créé à la première apparition de l'onglet.</summary>
public partial class TerminalView : UserControl
{
    private WebView2? _web;
    private TerminalBridge? _bridge;
    private WebView2MissingPanel? _missing;
    private bool _initializing;

    public TerminalView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            AttachFilesPanel(Tab?.FilesPanel);
            _ = TryInitAsync();
        };
        IsVisibleChanged += (_, _) => _ = TryInitAsync();
        Unloaded += (_, _) =>
        {
            AttachFilesPanel(null);
            Release();
        };
        DataContextChanged += (_, _) =>
        {
            if (IsLoaded)
            {
                AttachFilesPanel(Tab?.FilesPanel);
            }
        };
    }

    private static double _filesWidth = 300;
    private FilesPanelViewModel? _files;
    private SftpBrowserViewModel? _shownBrowser;

    private void AttachFilesPanel(FilesPanelViewModel? files)
    {
        if (ReferenceEquals(_files, files))
        {
            return;
        }

        if (_files is not null)
        {
            _files.PropertyChanged -= OnFilesPanelChanged;
        }

        _files = files;
        _shownBrowser = null;
        BrowserHost.Content = null;
        if (files is not null)
        {
            files.PropertyChanged += OnFilesPanelChanged;
        }

        ApplyFilesPanel();
    }

    private void OnFilesPanelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FilesPanelViewModel.IsOpen) or nameof(FilesPanelViewModel.Browser))
        {
            ApplyFilesPanel();
        }
    }

    private void ApplyFilesPanel()
    {
        var open = _files is { IsAvailable: true, IsOpen: true };
        FilesColumn.Width = new GridLength(open ? _filesWidth : 0);
        FilesSplitterColumn.Width = new GridLength(open ? 5 : 0);
        FilesPanelHost.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        FilesSplitter.Visibility = FilesPanelHost.Visibility;
        var browser = open ? _files!.Browser : null;
        if (!ReferenceEquals(browser, _shownBrowser))
        {
            _shownBrowser = browser;
            BrowserHost.Content = browser is null ? null : new SftpPanelView(browser, _files!.Transfers);
        }
    }

    private void OnFilesSplitterDragged(object sender, DragCompletedEventArgs e)
    {
        _filesWidth = Math.Clamp(FilesColumn.ActualWidth, 180, 900);
        FilesColumn.Width = new GridLength(_filesWidth);
    }

    private void OnCloseFiles(object sender, RoutedEventArgs e)
    {
        if (_files is not null)
        {
            _files.IsOpen = false;
        }

        _bridge?.FocusTerminal();
    }

    private TerminalTabViewModel? Tab => DataContext as TerminalTabViewModel;

    private async Task TryInitAsync()
    {
        if (_web is not null || _missing is not null || _initializing || !IsLoaded || !IsVisible || Tab is not { } tab)
        {
            return;
        }

        _initializing = true;
        try
        {
            var host = AppHost.Current;
            var env = await host.Get<IWebView2EnvironmentProvider>().GetEnvironmentAsync();
            var web = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x1e, 0x1e, 0x1e) };
            ContentHost.Children.Add(web);
            await web.EnsureCoreWebView2Async(env);
            var core = web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
#if DEBUG
            core.Settings.AreDevToolsEnabled = true;
#else
            core.Settings.AreDevToolsEnabled = false;
#endif
            TerminalAssetServer.Install(core);
            _web = web;
            _bridge = new TerminalBridge(core, tab, host.Get<IAppSettingsStore>());
            _bridge.SearchResultsReceived += OnSearchResults;
            _bridge.HotkeyPressed += OnHotkey;
            _bridge.Start();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Initialisation du terminal impossible", ex);
            ShowMissing(ex is WebView2RuntimeMissingException ? ex.Message : "Impossible d'initialiser le terminal : " + ex.Message);
        }
        finally
        {
            _initializing = false;
        }
    }

    private void ShowMissing(string message)
    {
        ContentHost.Children.Clear();
        _web = null;
        _missing = new WebView2MissingPanel();
        _missing.SetDetail(message);
        ContentHost.Children.Add(_missing);
    }

    private void Release()
    {
        _bridge?.Dispose();
        _bridge = null;
        if (_web is not null)
        {
            ContentHost.Children.Remove(_web);
            _web.Dispose();
            _web = null;
        }
    }

    private void OnHotkey(string combo)
    {
        var host = AppHost.Current;
        var tabs = host.Get<ITabService>();
        switch (combo)
        {
            case "Ctrl+Tab": tabs.ActivateNext(); break;
            case "Ctrl+Shift+Tab": tabs.ActivateNext(backwards: true); break;
            case "Ctrl+Shift+T": _ = tabs.ReopenLastClosedAsync(); break;
            case "Ctrl+Shift+W": if (Tab is { } t) { _ = tabs.CloseAsync(t); } break;
            case "Ctrl+Shift+K": if (host.TryGet<IShellCommands>(out var shell)) { shell.OpenCommandPalette(); } break;
            case "Ctrl+Shift+F": ToggleSearch(); break;
            case "Ctrl+Shift+E": if (_files is { IsAvailable: true } f) { f.IsOpen = !f.IsOpen; } break;
        }
    }

    private void ToggleSearch()
    {
        if (SearchBar.Visibility == Visibility.Visible)
        {
            CloseSearch();
            return;
        }

        SearchBar.Visibility = Visibility.Visible;
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void CloseSearch()
    {
        SearchBar.Visibility = Visibility.Collapsed;
        SearchCount.Text = string.Empty;
        _bridge?.ClearSearch();
        _bridge?.FocusTerminal();
        _web?.Focus();
    }

    private void RunSearch(bool next) =>
        _bridge?.Search(SearchBox.Text, next, CaseToggle.IsChecked == true, RegexToggle.IsChecked == true);

    private void OnSearchResults(int index, int count) =>
        SearchCount.Text = count <= 0 ? "Aucun résultat" : $"{index + 1} / {count}";

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchBox.Text.Length == 0)
        {
            SearchCount.Text = string.Empty;
            _bridge?.ClearSearch();
        }
        else
        {
            RunSearch(true);
        }
    }

    private void OnSearchOptionChanged(object sender, RoutedEventArgs e) => RunSearch(true);

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            RunSearch((Keyboard.Modifiers & ModifierKeys.Shift) == 0);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CloseSearch();
            e.Handled = true;
        }
    }

    private void OnSearchNext(object sender, RoutedEventArgs e) => RunSearch(true);

    private void OnSearchPrevious(object sender, RoutedEventArgs e) => RunSearch(false);

    private void OnCloseSearch(object sender, RoutedEventArgs e) => CloseSearch();

    private async void OnReconnect(object sender, RoutedEventArgs e)
    {
        if (Tab is { } tab)
        {
            await tab.ReconnectAsync();
        }
    }

    private void OnCancelConnect(object sender, RoutedEventArgs e) => Tab?.CancelConnect();
}
