using System.Windows;
using Thor.App.Themes;
using Thor.Core.Persistence;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Thor.App.Services.Shell;

public sealed class ThemeService : IThemeService
{
    private static bool _loadedHandlerRegistered;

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
        RegisterLoadedHandler();
        RefreshOpenWindows();
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    // les fenêtres ouvertes après le changement de thème (Paramètres, éditeur…) reçoivent aussi le bon fond
    private static void RegisterLoadedHandler()
    {
        if (_loadedHandlerRegistered)
        {
            return;
        }

        _loadedHandlerRegistered = true;
        EventManager.RegisterClassHandler(typeof(FluentWindow), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is FluentWindow window)
            {
                UpdateWindow(window, ApplicationThemeManager.GetAppTheme());
            }
        }));
    }

    // WPF-UI ne met à jour que la fenêtre principale : les autres (Paramètres…) gardaient le fond et la barre de titre de l'ancien thème.
    private static void RefreshOpenWindows()
    {
        var applied = ApplicationThemeManager.GetAppTheme();
        foreach (var window in System.Windows.Application.Current?.Windows.OfType<FluentWindow>() ?? [])
        {
            UpdateWindow(window, applied);
        }
    }

    private static void UpdateWindow(FluentWindow window, ApplicationTheme applied)
    {
        WindowBackgroundManager.UpdateBackground(window, applied, window.WindowBackdropType);
        PaintContent(window);
    }

    // Mica (fond transparent imposé par WPF-UI) laisse voir le gris du système : le contenu de chaque fenêtre est peint
    // avec ThemePalette.WindowBackgroundKey, marine en bleu nuit et transparent sinon
    private static void PaintContent(FluentWindow window)
    {
        switch (window.Content)
        {
            case System.Windows.Controls.Panel panel:
                panel.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, ThemePalette.WindowBackgroundKey);
                break;
            case System.Windows.Controls.Border border:
                border.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, ThemePalette.WindowBackgroundKey);
                break;
        }
    }
}
