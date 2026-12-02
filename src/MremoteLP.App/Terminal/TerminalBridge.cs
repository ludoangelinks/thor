using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using MremoteLP.App.ViewModels.Tabs;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Persistence;
using MremoteLP.Protocols;
using Wpf.Ui.Appearance;

namespace MremoteLP.App.Terminal;

/// <summary>Relie un CoreWebView2 (xterm.js) à un onglet terminal : entrées, sorties, taille, presse-papiers.</summary>
public sealed class TerminalBridge : IDisposable
{
    private const int ChunkSize = 48 * 1024;

    private readonly CoreWebView2 _web;
    private readonly TerminalTabViewModel _tab;
    private readonly IAppSettingsStore _settings;
    private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;
    private readonly ConcurrentQueue<(byte[] Data, long End)> _pending = new();
    private readonly DispatcherTimer _flushTimer;
    private long _replayEnd;
    private bool _ready;
    private bool _disposed;

    public TerminalBridge(CoreWebView2 web, TerminalTabViewModel tab, IAppSettingsStore settings)
    {
        _web = web;
        _tab = tab;
        _settings = settings;
        _flushTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(16) };
        _flushTimer.Tick += (_, _) => Flush();
    }

    public event Action<int, int>? SearchResultsReceived;

    public event Action<string>? HotkeyPressed;

    public void Start()
    {
        _web.WebMessageReceived += OnWebMessage;
        _web.NavigationCompleted += OnNavigationCompleted;
        _tab.OutputReceived += OnOutput;
        _tab.PropertyChanged += OnTabPropertyChanged;
        _settings.Changed += OnSettingsChanged;
        ApplicationThemeManager.Changed += OnThemeChanged;
        _web.Navigate(TerminalAssetServer.PageUrl);
    }

    public void Search(string query, bool next, bool caseSensitive, bool regex) =>
        Post(TerminalMessages.Search(query, next, caseSensitive, regex));

    public void ClearSearch() => Post(TerminalMessages.Simple("searchClear"));

    public void FocusTerminal() => Post(TerminalMessages.Simple("focus"));

    private void Post(string json)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _web.PostWebMessageAsString(json);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Message vers le terminal impossible", ex);
        }
    }

    private void SendConfig(bool init)
    {
        var s = _settings.Current;
        var dark = ApplicationThemeManager.GetAppTheme() != ApplicationTheme.Light;
        Post(TerminalMessages.Config(s.TerminalFontFamily, s.TerminalFontSize, s.TerminalScrollback, dark, s.TerminalCopyOnSelect, s.TerminalRightClickPaste, s.TerminalHighlighting, init));
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess)
        {
            SendConfig(init: true);
        }
        else
        {
            AppLog.Warn("Chargement de la page terminal en échec : " + e.WebErrorStatus);
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => _dispatcher.BeginInvoke(() => SendConfig(init: false));

    private void OnThemeChanged(ApplicationTheme theme, System.Windows.Media.Color accent) => _dispatcher.BeginInvoke(() => SendConfig(init: false));

    private void OnTabPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SessionTabViewModel.State) or nameof(SessionTabViewModel.ShowReconnect) && _ready)
        {
            SendStatus();
        }
    }

    private void SendStatus()
    {
        var state = _tab.ShowReconnect ? "disconnected" : _tab.State == ConnectionState.Connected ? "connected" : "connecting";
        Post(TerminalMessages.Status(state, _tab.StatusText));
    }

    private void OnOutput(byte[] data, long end)
    {
        _pending.Enqueue((data, end));
        _dispatcher.BeginInvoke(() =>
        {
            if (_ready && !_flushTimer.IsEnabled)
            {
                _flushTimer.Start();
            }
        });
    }

    private void Flush()
    {
        if (_disposed)
        {
            return;
        }

        using var buffer = new MemoryStream();
        while (_pending.TryDequeue(out var item))
        {
            if (item.End > _replayEnd)
            {
                buffer.Write(item.Data);
            }
        }

        if (buffer.Length == 0)
        {
            _flushTimer.Stop();
            return;
        }

        SendOutput(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    private void SendOutput(ReadOnlySpan<byte> data)
    {
        for (var offset = 0; offset < data.Length; offset += ChunkSize)
        {
            Post(TerminalMessages.Output(data.Slice(offset, Math.Min(ChunkSize, data.Length - offset))));
        }
    }

    private void OnReady(TerminalMessage msg)
    {
        _tab.ApplySize(msg.GetInt("cols"), msg.GetInt("rows"), 0, 0);
        var (snapshot, end) = _tab.Ring.Snapshot();
        _replayEnd = end;
        if (snapshot.Length > 0)
        {
            SendOutput(snapshot);
        }

        _ready = true;
        SendStatus();
        _ = _tab.StartAsync();
        Flush();
    }

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        string? json;
        try
        {
            json = e.TryGetWebMessageAsString();
        }
        catch (ArgumentException)
        {
            return;
        }

        var msg = TerminalMessages.Parse(json);
        if (msg is null || _disposed)
        {
            return;
        }

        switch (msg.Type)
        {
            case "ready": OnReady(msg); break;
            case "input": _ = SendInputAsync(msg.GetString("data"), binary: false); break;
            case "binary": _ = SendInputAsync(msg.GetString("data"), binary: true); break;
            case "resize": _tab.ApplySize(msg.GetInt("cols"), msg.GetInt("rows"), msg.GetInt("width"), msg.GetInt("height")); break;
            case "copy": CopyToClipboard(msg.GetString("text")); break;
            case "requestPaste": Paste(); break;
            case "openLink": OpenLink(msg.GetString("uri")); break;
            case "searchResults": SearchResultsReceived?.Invoke(msg.GetInt("index"), msg.GetInt("count")); break;
            case "hotkey": HotkeyPressed?.Invoke(msg.GetString("combo") ?? string.Empty); break;
            case "reconnect": _ = _tab.ReconnectAsync(); break;
            case "cwd": _tab.FilesPanel.OnTerminalDirectory(msg.GetString("user"), msg.GetString("path")); break;
        }
    }

    private async Task SendInputAsync(string? data, bool binary)
    {
        try
        {
            await _tab.SendTextAsync(data ?? string.Empty, binary).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Envoi de saisie au terminal impossible", ex);
        }
    }

    private static void CopyToClipboard(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        try
        {
            Clipboard.SetText(text);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Copie vers le presse-papiers impossible", ex);
        }
    }

    private void Paste()
    {
        try
        {
            if (Clipboard.ContainsText())
            {
                Post(TerminalMessages.Paste(Clipboard.GetText()));
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Lecture du presse-papiers impossible", ex);
        }
    }

    private static void OpenLink(string? uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || parsed.Scheme is not ("http" or "https"))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(parsed.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Ouverture du lien impossible", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _flushTimer.Stop();
        _tab.OutputReceived -= OnOutput;
        _tab.PropertyChanged -= OnTabPropertyChanged;
        _settings.Changed -= OnSettingsChanged;
        ApplicationThemeManager.Changed -= OnThemeChanged;
        try
        {
            _web.WebMessageReceived -= OnWebMessage;
            _web.NavigationCompleted -= OnNavigationCompleted;
        }
        catch (Exception)
        {
            // WebView2 déjà libéré
        }
    }
}
