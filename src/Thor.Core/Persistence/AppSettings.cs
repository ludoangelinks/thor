namespace Thor.Core.Persistence;

public enum AppTheme { Dark, Light, System, NightBlue }

public record WindowPlacementSettings(double Left, double Top, double Width, double Height, bool IsMaximized);

public class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public string UiFontFamily { get; set; } = UiFontOptions.DefaultFamily;
    public double UiFontSize { get; set; } = UiFontOptions.DefaultSize;
    public string TerminalFontFamily { get; set; } = "Cascadia Mono, Consolas, monospace";
    public double TerminalFontSize { get; set; } = 14;
    public bool TerminalCopyOnSelect { get; set; } = true;
    public bool TerminalRightClickPaste { get; set; } = true;
    public bool TerminalHighlighting { get; set; } = true;
    public int TerminalScrollback { get; set; } = 10000;
    public string? SessionsFilePath { get; set; }
    public bool RestoreTabsOnStartup { get; set; }
    public List<Guid> LastOpenSessionIds { get; set; } = [];
    public double TreePaneWidth { get; set; } = 280;
    public bool TreePaneCollapsed { get; set; }
    public bool ConfigurationPaneVisible { get; set; } = true;
    public double ConfigurationPaneHeight { get; set; } = 340;
    public bool ShowFavoritesOnly { get; set; }
    public WindowPlacementSettings? Window { get; set; }
    public bool CheckUpdatesOnStartup { get; set; } = true;
    public string? SkippedUpdateVersion { get; set; }
}

public interface IAppSettingsStore
{
    AppSettings Current { get; }

    event EventHandler? Changed;

    Task LoadAsync(CancellationToken ct = default);

    Task SaveAsync(CancellationToken ct = default);
}
