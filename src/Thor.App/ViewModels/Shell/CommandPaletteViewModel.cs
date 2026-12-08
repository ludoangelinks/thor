using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Thor.App.Composition;
using Thor.App.Services;
using Thor.Core.Model;
using Thor.Core.Persistence;

namespace Thor.App.ViewModels.Shell;

public sealed record PaletteItem(SessionNode Session, string Title, string Subtitle, string Path)
{
    /// <summary>Nom annoncé par les lecteurs d'écran.</summary>
    public override string ToString() => Title;
}

/// <summary>Palette Ctrl+K : recherche floue (sous-séquence, insensible à la casse et aux accents) parmi les sessions.</summary>
public sealed partial class CommandPaletteViewModel(AppHost host) : ObservableObject
{
    private const int MaxResults = 40;
    private readonly List<(PaletteItem Item, string Haystack)> _index = BuildIndex(host.Get<ISessionStore>().Document);

    [ObservableProperty]
    private string _query = "";

    [ObservableProperty]
    private ObservableCollection<PaletteItem> _results = [];

    [ObservableProperty]
    private PaletteItem? _selected;

    public void Refresh() => OnQueryChanged(Query);

    public void MoveSelection(int delta)
    {
        if (Results.Count == 0)
        {
            return;
        }

        var index = Selected is null ? -1 : Results.IndexOf(Selected);
        Selected = Results[Math.Clamp(index + delta, 0, Results.Count - 1)];
    }

    public async Task<bool> ConnectSelectedAsync()
    {
        if (Selected is null)
        {
            return false;
        }

        await host.Get<ITabService>().OpenAsync(Selected.Session);
        return true;
    }

    partial void OnQueryChanged(string value)
    {
        var q = Normalize(value.Trim());
        IEnumerable<PaletteItem> items = q.Length == 0
            ? _index.Select(e => e.Item)
                .OrderByDescending(i => i.Session.IsFavorite)
                .ThenByDescending(i => i.Session.LastConnectedUtc ?? DateTimeOffset.MinValue)
                .Take(MaxResults)
            : _index.Select(e => (e.Item, Score: Score(q, e.Haystack)))
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .Take(MaxResults)
                .Select(x => x.Item);
        Results = new ObservableCollection<PaletteItem>(items);
        Selected = Results.FirstOrDefault();
    }

    private static List<(PaletteItem, string)> BuildIndex(SessionDocument document) =>
        document.EnumerateSessions().Select(s =>
        {
            var path = FolderPath(s);
            var item = new PaletteItem(s, s.Name, $"{s.Host} · {s.Protocol.ToString().ToUpperInvariant()}", path);
            return (item, Normalize($"{s.Name} {s.Host} {path}"));
        }).ToList();

    private static string FolderPath(TreeNode node)
    {
        var parts = new List<string>();
        for (var p = node.Parent; p is { Parent: not null }; p = p.Parent)
        {
            parts.Insert(0, p.Name);
        }

        return string.Join(" / ", parts);
    }

    /// <summary>Score de sous-séquence : bonus pour les caractères consécutifs et les débuts de mot ; 0 = pas de correspondance.</summary>
    internal static int Score(string query, string text)
    {
        var score = 0;
        var position = 0;
        var previousMatch = -2;
        foreach (var c in query)
        {
            var found = text.IndexOf(c, position);
            if (found < 0)
            {
                return 0;
            }

            score += 1;
            if (found == previousMatch + 1)
            {
                score += 8;
            }

            if (found == 0 || text[found - 1] is ' ' or '-' or '.' or '_' or '/')
            {
                score += 10;
            }

            previousMatch = found;
            position = found + 1;
        }

        return score + (text.Contains(query, StringComparison.Ordinal) ? 30 : 0) - Math.Min(text.Length / 10, 5);
    }

    internal static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }
}
