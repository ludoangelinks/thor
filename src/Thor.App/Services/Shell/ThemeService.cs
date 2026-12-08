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

    public string CurrentFontFamily { get; private set; } = UiFontOptions.DefaultFamily;

    public double CurrentFontSize { get; private set; } = UiFontOptions.DefaultSize;

    public void ApplyFont(string fontFamily, double fontSize)
    {
        CurrentFontFamily = UiFontOptions.NormalizeFamily(fontFamily);
        CurrentFontSize = UiFontOptions.NormalizeSize(fontSize);
        var s = CurrentFontSize;
        var resources = System.Windows.Application.Current?.Resources;
        if (resources is not null)
        {
            resources["ThorUiFontFamily"] = new System.Windows.Media.FontFamily(CurrentFontFamily);
            resources["ThorUiFontSize"] = s;
            resources["ThorUiFontSizeSmall"] = s - 1;
            resources["ThorUiFontSizeLarge"] = s + 2;
            resources["ThorUiFontSizeTitle"] = s + 6;
            resources["ThorControlHeight"] = Math.Round(2 * s);
            resources["ThorCompactControlHeight"] = Math.Round(1.85 * s);
            resources["ThorTreeItemHeight"] = s + 8;
            resources["ThorTabHeaderHeight"] = Math.Round(2.33 * s);
            resources["ThorToolbarButtonHeight"] = Math.Round(2.33 * s);
            resources["ThorToolbarButtonWidth"] = Math.Round(2.67 * s);
            resources["ThorControlPadding"] = new Thickness(6, 2, 6, 2);
            resources["ThorCompactPadding"] = new Thickness(4, 1, 4, 1);
            // surcharge de la taille de contenu des contrôles WPF-UI (clé présente dans Wpf.Ui 4.3.0)
            resources["ControlContentThemeFontSize"] = s;
            // densité des contrôles WPF-UI : leurs propres clés (remplacer leurs styles implicites ferait perdre le thème)
            var padding = new Thickness(8, Math.Round(s / 4), 6, Math.Round(s / 4));
            resources["TextControlThemeMinHeight"] = Math.Round(2 * s);
            resources["TextControlThemePadding"] = padding;
            resources["ButtonPadding"] = new Thickness(10, Math.Round(s / 4), 10, Math.Round(s / 4));
            resources["ComboBoxMinHeight"] = Math.Round(2 * s);
            resources["ComboBoxPadding"] = padding;
            resources["ComboBoxEditableTextPadding"] = padding;
            resources["TreeViewItemFontSize"] = s;
            resources["TreeViewItemMinHeight"] = s + 10;
        }

        RegisterLoadedHandler();
        foreach (var window in System.Windows.Application.Current?.Windows.OfType<FluentWindow>() ?? [])
        {
            ApplyFontTo(window);
        }

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private static void ApplyFontTo(FluentWindow window)
    {
        window.SetResourceReference(System.Windows.Controls.Control.FontFamilyProperty, "ThorUiFontFamily");
        window.SetResourceReference(System.Windows.Controls.Control.FontSizeProperty, "ThorUiFontSize");
    }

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
                ApplyFontTo(window);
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
