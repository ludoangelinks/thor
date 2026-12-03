using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Wpf.Ui.Appearance;

namespace Thor.App.Themes;

/// <summary>
/// Couleurs propres à Thor par-dessus WPF-UI : sombre gris anthracite, clair blanc cassé, bleu nuit (variante du
/// sombre) ; icônes de nœuds néon (dégradé + halo) en sombre et bleu nuit, sans halo et plus soutenues en clair.
/// Réappliqué à chaque changement de thème.
/// </summary>
public static class ThemePalette
{
    public static readonly Color NightBlueAccent = Rgb(0x3B, 0x82, 0xF6);

    /// <summary>Fond peint sous le contenu des fenêtres : marine en bleu nuit (Mica resterait gris), transparent sinon.</summary>
    public const string WindowBackgroundKey = "ThorWindowBackgroundBrush";

    private static readonly Dictionary<string, Color> Dark = new()
    {
        ["ApplicationBackgroundColor"] = Rgb(0x26, 0x2A, 0x31),
        ["SolidBackgroundFillColorBase"] = Rgb(0x26, 0x2A, 0x31),
        ["SolidBackgroundFillColorBaseAlt"] = Rgb(0x1F, 0x23, 0x29),
        ["SolidBackgroundFillColorSecondary"] = Rgb(0x22, 0x26, 0x2C),
        ["SolidBackgroundFillColorTertiary"] = Rgb(0x2C, 0x30, 0x38),
        ["SolidBackgroundFillColorQuarternary"] = Rgb(0x31, 0x36, 0x3E),
        ["ControlSolidFillColorDefault"] = Rgb(0x3A, 0x3F, 0x48),
        ["SystemFillColorSolidNeutralBackground"] = Rgb(0x2E, 0x33, 0x3B),
    };

    // bleu nuit : fonds marine, lignes bleu ardoise, textes blanc bleuté
    private static readonly Dictionary<string, Color> NightBlue = new()
    {
        ["ApplicationBackgroundColor"] = Rgb(0x0F, 0x1A, 0x2B),
        ["SolidBackgroundFillColorBase"] = Rgb(0x0F, 0x1A, 0x2B),
        ["SolidBackgroundFillColorBaseAlt"] = Rgb(0x0A, 0x13, 0x21),
        ["SolidBackgroundFillColorSecondary"] = Rgb(0x0D, 0x17, 0x26),
        ["SolidBackgroundFillColorTertiary"] = Rgb(0x15, 0x23, 0x3A),
        ["SolidBackgroundFillColorQuarternary"] = Rgb(0x1A, 0x2A, 0x44),
        ["ControlSolidFillColorDefault"] = Rgb(0x1C, 0x2C, 0x46),
        ["SystemFillColorSolidNeutralBackground"] = Rgb(0x13, 0x21, 0x3A),
        ["ControlStrokeColorDefault"] = Rgb(0x22, 0x34, 0x4F),
        ["ControlStrokeColorSecondary"] = Rgb(0x2A, 0x3E, 0x5C),
        ["ControlStrongStrokeColorDefault"] = Rgb(0x3A, 0x52, 0x74),
        ["CardStrokeColorDefault"] = Rgb(0x1E, 0x2E, 0x48),
        ["DividerStrokeColorDefault"] = Rgb(0x1E, 0x2E, 0x48),
        ["TextFillColorPrimary"] = Rgb(0xE8, 0xEE, 0xF7),
        ["TextFillColorSecondary"] = Rgb(0xB4, 0xC2, 0xD6),
        ["TextFillColorTertiary"] = Rgb(0x83, 0x94, 0xAD),
    };

    private static readonly Dictionary<string, Color> Light = new()
    {
        ["ApplicationBackgroundColor"] = Rgb(0xEE, 0xF0, 0xF3),
        ["SolidBackgroundFillColorBase"] = Rgb(0xEE, 0xF0, 0xF3),
        ["SolidBackgroundFillColorBaseAlt"] = Rgb(0xE4, 0xE7, 0xEB),
        ["SolidBackgroundFillColorSecondary"] = Rgb(0xE8, 0xEB, 0xEF),
        ["SolidBackgroundFillColorTertiary"] = Rgb(0xF3, 0xF4, 0xF6),
        ["SolidBackgroundFillColorQuarternary"] = Rgb(0xF7, 0xF8, 0xFA),
        ["ControlSolidFillColorDefault"] = Rgb(0xF7, 0xF8, 0xFA),
        ["SystemFillColorSolidNeutralBackground"] = Rgb(0xE8, 0xEB, 0xEF),
        ["TextFillColorPrimary"] = Rgb(0x10, 0x12, 0x16),
        ["TextFillColorSecondary"] = Rgb(0x2B, 0x30, 0x37),
        ["TextFillColorTertiary"] = Rgb(0x45, 0x4B, 0x55),
    };

    private static readonly ResourceDictionary Overrides = [];

    /// <summary>Variante bleu nuit du thème sombre (WPF-UI ne connaît que clair et sombre).</summary>
    public static bool IsNightBlue { get; set; }

    /// <summary>Thème Thor effectivement affiché : « dark », « night » ou « light » (terminal compris).</summary>
    public static string Current => ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Light
        ? "light"
        : IsNightBlue ? "night" : "dark";

    /// <summary>Levé après chaque application de la palette (changement de thème ou de variante).</summary>
    public static event Action? Applied;

    public static void Attach()
    {
        ApplicationThemeManager.Changed += (theme, _) => Apply(theme);
        Apply(ApplicationThemeManager.GetAppTheme());
    }

    /// <summary>Réapplique la palette, après un changement de variante sans changement de thème WPF-UI.</summary>
    public static void Refresh() => Apply(ApplicationThemeManager.GetAppTheme());

    private static void Apply(ApplicationTheme theme)
    {
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        resources.MergedDictionaries.Remove(Overrides);
        Overrides.Clear();
        var palette = theme switch
        {
            ApplicationTheme.Light => Light,
            ApplicationTheme.Dark => IsNightBlue ? NightBlue : Dark,
            _ => null,
        };
        if (palette is null)
        {
            return;
        }

        foreach (var (key, color) in palette)
        {
            AddColor(key, color);
        }

        AddColor("ApplicationBackgroundColorDark", (IsNightBlue ? NightBlue : Dark)["ApplicationBackgroundColor"]);
        AddColor("ApplicationBackgroundColorLight", Light["ApplicationBackgroundColor"]);
        Overrides[WindowBackgroundKey] = theme == ApplicationTheme.Dark && IsNightBlue
            ? Freeze(new SolidColorBrush(NightBlue["ApplicationBackgroundColor"]))
            : Brushes.Transparent;
        if (theme == ApplicationTheme.Light)
        {
            Overrides["NodeIconBrush"] = LightIconBrush();
            Overrides["NodeIconEffect"] = Freeze(new DropShadowEffect { ShadowDepth = 0, BlurRadius = 0, Opacity = 0 });
        }

        resources.MergedDictionaries.Add(Overrides);
        Applied?.Invoke();
    }

    // icônes du thème clair : trait plein bleu marine -> sarcelle -> olive -> or, sans halo (lisible sur fond clair)
    private static Brush LightIconBrush()
    {
        var brush = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(2, 22),
            EndPoint = new Point(22, 2),
            GradientStops =
            [
                new GradientStop(Rgb(0x1D, 0x4E, 0x89), 0),
                new GradientStop(Rgb(0x27, 0x6F, 0x8F), 0.35),
                new GradientStop(Rgb(0x5E, 0x92, 0x6A), 0.62),
                new GradientStop(Rgb(0xC2, 0xAE, 0x1F), 1),
            ],
        };
        return Freeze(brush);
    }

    private static void AddColor(string key, Color color)
    {
        Overrides[key] = color;
        Overrides[key + "Brush"] = Freeze(new SolidColorBrush(color));
    }

    private static T Freeze<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
}
