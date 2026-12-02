namespace MremoteLP.Core.Import.MobaXterm;

internal sealed record MobaXtermBookmark(string Name, string Value);

internal sealed record MobaXtermSection(string Name, string SubRep, IReadOnlyList<MobaXtermBookmark> Bookmarks);

/// <summary>Lit les sections [Bookmarks] et [Bookmarks_N] d'un fichier MobaXterm.ini / .mxtsessions.</summary>
internal static class MobaXtermIniReader
{
    public static bool HasBookmarks(string filePath)
    {
        try
        {
            return File.ReadLines(filePath).Any(l => IsBookmarkSection(l.Trim()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static IReadOnlyList<MobaXtermSection> Read(string filePath)
    {
        var sections = new List<MobaXtermSection>();
        string? name = null;
        var subRep = string.Empty;
        var bookmarks = new List<MobaXtermBookmark>();

        void Flush()
        {
            if (name is not null)
            {
                sections.Add(new MobaXtermSection(name, subRep, bookmarks.ToList()));
            }

            bookmarks.Clear();
            subRep = string.Empty;
        }

        foreach (var raw in File.ReadLines(filePath))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(';'))
            {
                continue;
            }

            if (line.StartsWith('['))
            {
                Flush();
                name = IsBookmarkSection(line) ? line.Trim('[', ']') : null;
                continue;
            }

            if (name is null)
            {
                continue;
            }

            var eq = line.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();
            if (key.Equals("SubRep", StringComparison.OrdinalIgnoreCase))
            {
                subRep = value;
            }
            else if (!key.Equals("ImgNum", StringComparison.OrdinalIgnoreCase) && value.StartsWith('#'))
            {
                bookmarks.Add(new MobaXtermBookmark(key, value));
            }
        }

        Flush();
        return sections;
    }

    // « #<code>#<champs % séparés>#… » → (code, champs).
    public static bool TryParseValue(string value, out int code, out string[] fields)
    {
        code = 0;
        fields = [];
        var parts = value.Split('#');
        if (parts.Length < 3 || !int.TryParse(parts[1], out code))
        {
            return false;
        }

        fields = parts[2].Split('%');
        return true;
    }

    private static bool IsBookmarkSection(string line) =>
        line.StartsWith("[Bookmarks]", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("[Bookmarks_", StringComparison.OrdinalIgnoreCase);
}
