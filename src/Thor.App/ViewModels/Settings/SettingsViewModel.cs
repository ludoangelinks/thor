using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thor.App.Services;
using Thor.App.Services.Updates;
using Thor.App.Themes;
using Thor.Core;
using Thor.Core.Logging;
using Thor.Core.Persistence;

namespace Thor.App.ViewModels.Settings;

/// <summary>Réglages Général et Terminal, enregistrés ensemble par « Enregistrer ».</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private static readonly AppTheme[] Themes = [AppTheme.Dark, AppTheme.NightBlue, AppTheme.Light, AppTheme.System];

    private readonly IAppSettingsStore _settings;
    private readonly IThemeService _theme;
    private readonly ISessionStore _store;
    private readonly IDocumentSaver _saver;
    private readonly IDialogService _dialogs;
    private readonly IUpdateService? _updates;

    public SettingsViewModel(
        IAppSettingsStore settings,
        IThemeService theme,
        ISessionStore store,
        IDocumentSaver saver,
        IDialogService dialogs,
        IUpdateService? updates = null)
    {
        _updates = updates;
        _checkUpdatesOnStartup = settings.Current.CheckUpdatesOnStartup;
        _settings = settings;
        _theme = theme;
        _store = store;
        _saver = saver;
        _dialogs = dialogs;
        var current = settings.Current;
        _themeIndex = Math.Max(0, Array.IndexOf(Themes, current.Theme));
        _sessionsFilePath = current.SessionsFilePath ?? string.Empty;
        _restoreTabs = current.RestoreTabsOnStartup;
        _uiFontFamily = UiFontOptions.NormalizeFamily(current.UiFontFamily);
        _uiFontSize = UiFontOptions.NormalizeSize(current.UiFontSize);
        _fontFamily = current.TerminalFontFamily;
        _fontSize = current.TerminalFontSize;
        _copyOnSelect = current.TerminalCopyOnSelect;
        _rightClickPaste = current.TerminalRightClickPaste;
        _highlighting = current.TerminalHighlighting;
        _keepAliveSeconds = store.IsLoaded
            ? store.Document.Root.Settings.SshKeepAliveSeconds ?? Core.Model.ConnectionDefaults.SshKeepAliveSeconds
            : Core.Model.ConnectionDefaults.SshKeepAliveSeconds;
    }

    public string DefaultSessionsFile => AppPaths.DefaultSessionsFile;
    public IReadOnlyList<string> UiFontFamilies { get; } = UiFontCatalog.InstalledFamilies();

    public IReadOnlyList<UiFontSizeOption> UiFontSizes { get; } = UiFontOptions.Sizes
        .Select(s => new UiFontSizeOption(s, s == UiFontOptions.DefaultSize ? $"{s:0.#} px (par défaut)" : $"{s:0.#} px"))
        .ToList();

    // police et taille de l'interface : application et persistance immédiates
    [ObservableProperty]
    private string _uiFontFamily = UiFontOptions.DefaultFamily;

    [ObservableProperty]
    private double _uiFontSize = UiFontOptions.DefaultSize;

    partial void OnUiFontFamilyChanged(string value) => _ = ApplyUiFontAsync();

    partial void OnUiFontSizeChanged(double value) => _ = ApplyUiFontAsync();

    private async Task ApplyUiFontAsync()
    {
        try
        {
            var family = UiFontOptions.NormalizeFamily(UiFontFamily);
            var size = UiFontOptions.NormalizeSize(UiFontSize);
            _theme.ApplyFont(family, size);
            _settings.Current.UiFontFamily = family;
            _settings.Current.UiFontSize = size;
            await _settings.SaveAsync();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Enregistrement de la police de l'interface impossible", ex);
        }
    }


    [ObservableProperty]
    private int _themeIndex;

    [ObservableProperty]
    private string _sessionsFilePath;

    [ObservableProperty]
    private bool _restoreTabs;

    [ObservableProperty]
    private string _fontFamily;

    [ObservableProperty]
    private double _fontSize;

    [ObservableProperty]
    private bool _copyOnSelect;

    [ObservableProperty]
    private bool _rightClickPaste;

    [ObservableProperty]
    private bool _highlighting;

    [ObservableProperty]
    private int _keepAliveSeconds;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _checkUpdatesOnStartup;

    public string CurrentVersion => AppVersion.Display;

    private bool CanCheckUpdates() => _updates is not null;

    [RelayCommand(CanExecute = nameof(CanCheckUpdates))]
    private Task CheckUpdatesAsync() => _updates!.CheckAndPromptAsync(true);

    [RelayCommand]
    private void BrowseSessionsFile()
    {
        var path = _dialogs.PickSaveFile(
            "Fichier de sessions",
            "Fichier de sessions (*.json)|*.json|Tous les fichiers|*.*",
            "sessions.json");
        if (!string.IsNullOrEmpty(path))
        {
            SessionsFilePath = path;
        }
    }

    [RelayCommand]
    private void ResetSessionsFile() => SessionsFilePath = string.Empty;

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            var current = _settings.Current;
            var newPath = string.IsNullOrWhiteSpace(SessionsFilePath) ? null : SessionsFilePath.Trim();
            var pathChanged = !string.Equals(current.SessionsFilePath, newPath, StringComparison.OrdinalIgnoreCase);
            current.Theme = Themes[Math.Clamp(ThemeIndex, 0, Themes.Length - 1)];
            current.SessionsFilePath = newPath;
            current.RestoreTabsOnStartup = RestoreTabs;
            current.TerminalFontFamily = string.IsNullOrWhiteSpace(FontFamily) ? new AppSettings().TerminalFontFamily : FontFamily.Trim();
            current.TerminalFontSize = Math.Clamp(FontSize, 8, 48);
            current.TerminalCopyOnSelect = CopyOnSelect;
            current.TerminalRightClickPaste = RightClickPaste;
            current.TerminalHighlighting = Highlighting;
            current.CheckUpdatesOnStartup = CheckUpdatesOnStartup;
            await _settings.SaveAsync();
            _theme.Apply(current.Theme);
            await SaveKeepAliveAsync();
            StatusText = pathChanged
                ? "Réglages enregistrés. Le nouveau fichier de sessions sera utilisé au prochain démarrage."
                : "Réglages enregistrés.";
        }
        catch (Exception ex)
        {
            AppLog.Warn("Enregistrement des réglages impossible", ex);
            StatusText = "Enregistrement impossible : " + ex.Message;
        }
    }

    private async Task SaveKeepAliveAsync()
    {
        if (!_store.IsLoaded)
        {
            return;
        }

        var value = Math.Clamp(KeepAliveSeconds, 0, 3600);
        if (_store.Document.Root.Settings.SshKeepAliveSeconds != value)
        {
            _store.Document.Root.Settings.SshKeepAliveSeconds = value;
            await _saver.SaveAsync();
        }
    }
}

/// <summary>Taille de police proposée dans la liste des réglages.</summary>
public sealed record UiFontSizeOption(double Value, string Label)
{
    /// <summary>Nom annoncé par les lecteurs d'écran.</summary>
    public override string ToString() => Label;
}
