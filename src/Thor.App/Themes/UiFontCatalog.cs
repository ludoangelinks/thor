using System.Windows.Media;
using Thor.Core.Persistence;

namespace Thor.App.Themes;

/// <summary>Polices d'interface proposées, limitées à celles réellement installées.</summary>
public static class UiFontCatalog
{
    public static IReadOnlyList<string> InstalledFamilies()
    {
        var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var family in Fonts.SystemFontFamilies)
        {
            installed.Add(family.Source);
        }

        return UiFontOptions.Families
            .Where(f => string.Equals(f, UiFontOptions.DefaultFamily, StringComparison.OrdinalIgnoreCase) || installed.Contains(f))
            .ToList();
    }
}
