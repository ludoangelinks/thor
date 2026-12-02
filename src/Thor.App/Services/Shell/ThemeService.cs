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
