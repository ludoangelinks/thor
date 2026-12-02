using System.Text;

namespace Thor.Core.Import.MobaXterm;

internal sealed record MobaXtermBookmark(string Name, string Value);

internal sealed record MobaXtermSection(string Name, string SubRep, IReadOnlyList<MobaXtermBookmark> Bookmarks);

/// <summary>Lit les sections [Bookmarks] et [Bookmarks_N] d'un fichier MobaXterm.ini / .mxtsessions.</summary>
internal static class MobaXtermIniReader
{
    public static bool HasBookmarks(string filePath)
    {
        try
        {
            return ReadLines(filePath).Any(l => IsBookmarkSection(l.Trim()));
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

        foreach (var raw in ReadLines(filePath))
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
            else if (!key.Equals("ImgNum", StringComparison.OrdinalIgnoreCase) && value.Contains('#'))
            {
                bookmarks.Add(new MobaXtermBookmark(key, value));
            }
        }

        Flush();
        return sections;
    }

    /// <summary>« [; logout]#<icône>#<type>%<champs>#… » → (type, champs) ; champs[0] est le type.</summary>
    public static bool TryParseValue(string value, out int type, out string[] fields)
    {
        type = 0;
        fields = [];
        var parts = value.Split('#');
        if (parts.Length < 3 || !int.TryParse(parts[1], out _))
        {
            return false;
        }

        fields = parts[2].Split('%');
        return int.TryParse(fields[0], out type);
    }

    public static string Unescape(string value) => value
        .Replace("__PTVIRG__", ";", StringComparison.Ordinal)
        .Replace("__DBLQUO__", "\"", StringComparison.Ordinal)
        .Replace("__PIPE__", "|", StringComparison.Ordinal)
        .Replace("__DIEZE__", "#", StringComparison.Ordinal)
        .Replace("__PERCENT__", "%", StringComparison.Ordinal);

    /// <summary>MobaXterm écrit en Windows-1252 ; UTF-8 accepté s'il est valide.</summary>
    private static IEnumerable<string> ReadLines(string filePath)
    {
        var bytes = File.ReadAllBytes(filePath);
        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            text = Encoding.GetEncoding(1252).GetString(bytes);
        }

        return text.Split('\n').Select(l => l.TrimEnd('\r'));
    }

    private static bool IsBookmarkSection(string line) =>
        line.StartsWith("[Bookmarks]", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("[Bookmarks_", StringComparison.OrdinalIgnoreCase);
}
