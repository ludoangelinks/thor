using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MremoteLP.Core.Model;

namespace MremoteLP.Core.Persistence;

/// <summary>Sérialisation JSON de sessions.json (schéma v2).</summary>
public static class SessionJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            AllowOutOfOrderMetadataProperties = true,
            WriteIndented = true,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }

    public static string Serialize(SessionDocument document) => JsonSerializer.Serialize(document, Options);

    /// <summary>Désérialise (migration incluse). Peut lever JsonException ou UnsupportedSchemaVersionException.</summary>
    public static SessionDocument Deserialize(string json)
    {
        var node = JsonNode.Parse(json) as JsonObject
            ?? throw new JsonException("Le document racine doit être un objet JSON.");
        SchemaMigrator.Migrate(node);
        return FromNode(node);
    }

    public static SessionDocument Clone(SessionDocument document) => Deserialize(Serialize(document));

    internal static SessionDocument FromNode(JsonObject node)
    {
        var document = node.Deserialize<SessionDocument>(Options)
            ?? throw new JsonException("Document vide.");
        document.RebuildParents();
        return document;
    }
}
