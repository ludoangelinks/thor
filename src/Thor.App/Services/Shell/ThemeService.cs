using Thor.App.Themes;
using Thor.Core.Persistence;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Thor.App.Services.Shell;

public sealed class ThemeService : IThemeService
{
    public AppTheme Current { get; private set; } = AppTheme.Dark;

    public event EventHandler? ThemeChanged;

    public void Apply(AppTheme theme)
    {
        Current = theme;
        ThemePalette.IsNightBlue = theme == AppTheme.NightBlue;
        switch (theme)
        {
            case AppTheme.Light:
                ApplicationThemeManager.Apply(ApplicationTheme.Light);
                break;
            case AppTheme.System:
                ApplicationThemeManager.ApplySystemTheme();
                break;
            default:
                ApplicationThemeManager.Apply(ApplicationTheme.Dark);
                break;
        }

        // bleu nuit : accent bleu vif ; les autres thèmes gardent l'accent de Windows (appliqué par WPF-UI)
        if (theme == AppTheme.NightBlue)
        {
            ApplicationAccentColorManager.Apply(ThemePalette.NightBlueAccent, ApplicationTheme.Dark);
        }

        // passer de sombre à bleu nuit ne change pas le thème WPF-UI : la palette est réappliquée explicitement
        ThemePalette.Refresh();
        RefreshOpenWindows();
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    // WPF-UI ne met à jour que la fenêtre principale : les autres (Paramètres…) gardaient le fond et la barre de titre de l'ancien thème.
    private static void RefreshOpenWindows()
    {
        var applied = ApplicationThemeManager.GetAppTheme();
        foreach (var window in System.Windows.Application.Current?.Windows.OfType<FluentWindow>() ?? [])
        {
            WindowBackgroundManager.UpdateBackground(window, applied, window.WindowBackdropType);
        }
    }
}
