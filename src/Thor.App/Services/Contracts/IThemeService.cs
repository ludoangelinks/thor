using Thor.Core.Persistence;

namespace Thor.App.Services;

public interface IThemeService
{
    AppTheme Current { get; }

    string CurrentFontFamily { get; }

    double CurrentFontSize { get; }

    event EventHandler? ThemeChanged;

    void Apply(AppTheme theme);

    /// <summary>Applique la police et la taille de l'interface (valeurs normalisées) à toutes les fenêtres.</summary>
    void ApplyFont(string fontFamily, double fontSize);
}
