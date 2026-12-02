using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Appearance;

namespace Thor.App.Themes;

/// <summary>Adoucit les fonds WPF-UI : sombre moins noir, clair moins blanc. Réappliqué à chaque changement de thème.</summary>
public static class ThemePalette
{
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

    private static readonly Dictionary<string, Color> Shared = new()
    {
        ["ApplicationBackgroundColorDark"] = Dark["ApplicationBackgroundColor"],
        ["ApplicationBackgroundColorLight"] = Light["ApplicationBackgroundColor"],
    };

    private static readonly ResourceDictionary Overrides = [];

    public static void Attach()
    {
        ApplicationThemeManager.Changed += (theme, _) => Apply(theme);
        Apply(ApplicationThemeManager.GetAppTheme());
    }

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
            ApplicationTheme.Dark => Dark,
            _ => null,
        };
        if (palette is null)
        {
            return;
        }

        foreach (var (key, color) in palette.Concat(Shared))
        {
            Overrides[key] = color;
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Overrides[key + "Brush"] = brush;
        }

        resources.MergedDictionaries.Add(Overrides);
    }

    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
}
