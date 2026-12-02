using System.Text.Json;
using Thor.Core.Logging;
using Thor.Core.Model;

namespace Thor.Core.Import.MobaXterm;

/// <summary>Type de session MobaXterm (1er champ après l'icône) et indices de ses champs séparés par « % » (0 = le type).</summary>
public sealed record MobaXtermTypeEntry(int Type, ProtocolKind Protocol, int HostIndex, int PortIndex, int UserIndex, string Label, bool Validated);

/// <summary>Types de session MobaXterm : 0 SSH, 4 RDP, 11 navigateur (format .mxtsessions documenté, vérifié sur un fichier réel).</summary>
public sealed class MobaXtermTypeTable
{
    public const int SshType = 0;
    public const int RdpType = 4;
    public const int BrowserType = 11;

    private MobaXtermTypeTable(IReadOnlyDictionary<int, MobaXtermTypeEntry> entries)
    {
        Entries = entries;
    }

    public IReadOnlyDictionary<int, MobaXtermTypeEntry> Entries { get; }

    public static MobaXtermTypeTable Default { get; } = new(BuildDefaults());

    public static MobaXtermTypeTable LoadOrDefault(string overridePath)
    {
        if (string.IsNullOrWhiteSpace(overridePath) || !File.Exists(overridePath))
        {
            return Default;
        }

        try
        {
            var merged = new Dictionary<int, MobaXtermTypeEntry>(Default.Entries);
            using var doc = JsonDocument.Parse(File.ReadAllText(overridePath), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new JsonException("Un tableau JSON est attendu.");
            }

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var entry = ParseEntry(item);
                if (entry is not null)
                {
                    merged[entry.Type] = entry;
                }
            }

            return new MobaXtermTypeTable(merged);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppLog.Warn("Table de types MobaXterm personnalisée illisible, valeurs par défaut utilisées.", ex);
            return Default;
        }
    }

    private static MobaXtermTypeEntry? ParseEntry(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("type", out var type) || !type.TryGetInt32(out var typeValue))
        {
            return null;
        }

        var protocolText = item.TryGetProperty("protocol", out var p) ? p.GetString() : null;
        ProtocolKind? protocol = protocolText?.Trim().ToLowerInvariant() switch
        {
            "ssh" => ProtocolKind.Ssh,
            "rdp" => ProtocolKind.Rdp,
            "web" => ProtocolKind.Web,
            _ => null,
        };
        if (protocol is null)
        {
            return null;
        }

        return new MobaXtermTypeEntry(
            typeValue,
            protocol.Value,
            Index(item, "hostIndex", 1),
            Index(item, "portIndex", -1),
            Index(item, "userIndex", -1),
            item.TryGetProperty("label", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() ?? protocolText! : protocolText!,
            item.TryGetProperty("validated", out var v) && v.ValueKind == JsonValueKind.True);
    }

    private static int Index(JsonElement item, string name, int fallback) =>
        item.TryGetProperty(name, out var e) && e.TryGetInt32(out var value) ? value : fallback;

    private static Dictionary<int, MobaXtermTypeEntry> BuildDefaults() => new()
    {
        [SshType] = new(SshType, ProtocolKind.Ssh, 1, 2, 3, "SSH", true),
        [RdpType] = new(RdpType, ProtocolKind.Rdp, 1, 2, 3, "RDP", true),
        [BrowserType] = new(BrowserType, ProtocolKind.Web, 1, -1, -1, "Navigateur", true),
    };
}
