using System.Text.Json;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;

namespace MremoteLP.Core.Import.MobaXterm;

/// <summary>Description d'un code de type de signet MobaXterm (indices dans la liste de champs séparés par « % »).</summary>
public sealed record MobaXtermTypeEntry(int Code, ProtocolKind Protocol, int HostIndex, int PortIndex, int UserIndex, string Label, bool Validated);

/// <summary>
/// Table isolée des codes de type MobaXterm. Les valeurs par défaut proviennent de la documentation
/// publique/communautaire et ne sont PAS validées sur des fichiers réels (surcharge JSON possible).
/// </summary>
public sealed class MobaXtermTypeTable
{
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
                    merged[entry.Code] = entry;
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
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("code", out var code) || !code.TryGetInt32(out var codeValue))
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
            codeValue,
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
        [109] = new(109, ProtocolKind.Ssh, 1, 2, 3, "SSH", false),
        [91] = new(91, ProtocolKind.Rdp, 1, 2, 3, "RDP", false),
        [151] = new(151, ProtocolKind.Web, 1, -1, -1, "Navigateur", false),
    };
}
