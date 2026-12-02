using System.Text.Json;

namespace MremoteLP.App.Terminal;

/// <summary>Message JS vers C# décodé (protocole section 11).</summary>
public sealed class TerminalMessage(string type, JsonElement root)
{
    public string Type { get; } = type;

    public string? GetString(string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    public int GetInt(string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var v) ? v : 0;
}

/// <summary>Construction et lecture des messages JSON échangés avec terminal-bridge.js.</summary>
public static class TerminalMessages
{
    public static TerminalMessage? Parse(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement.Clone();
            return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("type", out var t) && t.GetString() is { } type
                ? new TerminalMessage(type, root)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string Config(string fontFamily, double fontSize, int scrollback, bool dark, bool copyOnSelect, bool rightClickPaste, bool highlight, bool init) =>
        Serialize(new Dictionary<string, object?>
        {
            ["type"] = init ? "init" : "config",
            ["fontFamily"] = fontFamily,
            ["fontSize"] = fontSize,
            ["scrollback"] = scrollback,
            ["theme"] = dark ? "dark" : "light",
            ["copyOnSelect"] = copyOnSelect,
            ["rightClickPaste"] = rightClickPaste,
            ["highlight"] = highlight,
        });

    public static string Output(ReadOnlySpan<byte> data) =>
        Serialize(new Dictionary<string, object?> { ["type"] = "output", ["data"] = Convert.ToBase64String(data) });

    public static string Paste(string text) => Serialize(new Dictionary<string, object?> { ["type"] = "paste", ["text"] = text });

    public static string Search(string query, bool next, bool caseSensitive, bool regex) =>
        Serialize(new Dictionary<string, object?>
        {
            ["type"] = "search",
            ["query"] = query,
            ["direction"] = next ? "next" : "previous",
            ["caseSensitive"] = caseSensitive,
            ["regex"] = regex,
        });

    public static string Simple(string type) => Serialize(new Dictionary<string, object?> { ["type"] = type });

    public static string Status(string state, string? message) =>
        Serialize(new Dictionary<string, object?> { ["type"] = "status", ["state"] = state, ["message"] = message ?? string.Empty });

    private static string Serialize(Dictionary<string, object?> map) => JsonSerializer.Serialize(map);
}
