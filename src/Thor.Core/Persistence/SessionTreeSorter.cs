using System.Globalization;
using Thor.Core.Model;

namespace Thor.Core.Persistence;

/// <summary>Tri alphabétique d'un dossier et de ses sous-dossiers : dossiers d'abord, puis sessions, ordre naturel (« srv2 » avant « srv10 »).</summary>
public static class SessionTreeSorter
{
    private static readonly StringComparer NameComparer = StringComparer.Create(
        CultureInfo.GetCultureInfo("fr-FR"),
        CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);

    public static void Sort(FolderNode folder, bool descending)
    {
        var ordered = folder.Children
            .OrderBy(n => n is FolderNode ? 0 : 1)
            .ThenBy(n => n.Name ?? string.Empty, descending ? new ReverseComparer(NameComparer) : NameComparer)
            .ToList();
        folder.Children.Clear();
        folder.Children.AddRange(ordered);
        foreach (var child in ordered.OfType<FolderNode>())
        {
            Sort(child, descending);
        }
    }

    private sealed class ReverseComparer(IComparer<string> inner) : IComparer<string>
    {
        public int Compare(string? x, string? y) => inner.Compare(y, x);
    }
}
