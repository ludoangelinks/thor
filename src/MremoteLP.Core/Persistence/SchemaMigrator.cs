using System.Text.Json.Nodes;
using MremoteLP.Core.Model;
using MremoteLP.Core.Security;

namespace MremoteLP.Core.Persistence;

public interface ISchemaMigration
{
    int FromVersion { get; }

    void Migrate(JsonObject document);
}

/// <summary>Migration 1 -> 2 : version->schemaVersion, profiles->credentialProfiles, nodes->root.</summary>
internal sealed class MigrationV1ToV2 : ISchemaMigration
{
    public int FromVersion => 1;

    public void Migrate(JsonObject document)
    {
        document.Remove("version");
        document["schemaVersion"] = 2;

        if (document.Remove("profiles", out var profiles))
        {
            document["credentialProfiles"] = profiles;
        }
        else if (!document.ContainsKey("credentialProfiles"))
        {
            document["credentialProfiles"] = new JsonArray();
        }

        document.Remove("nodes", out var nodes);
        var root = new JsonObject
        {
            ["type"] = "folder",
            ["id"] = SessionDocument.RootId.ToString(),
            ["name"] = "Connexions",
            ["isExpanded"] = true,
            ["children"] = nodes ?? new JsonArray(),
        };
        document["root"] = root;
        document["knownHosts"] ??= new JsonArray();
        document["trustedCertificates"] ??= new JsonArray();
    }
}

public static class SchemaMigrator
{
    private static readonly ISchemaMigration[] Migrations = [new MigrationV1ToV2()];

    /// <summary>Version déclarée du document (absente => 1).</summary>
    public static int ReadVersion(JsonObject document)
    {
        var node = document["schemaVersion"] ?? document["version"];
        return node is null ? 1 : node.GetValue<int>();
    }

    /// <summary>Migre en place vers la version courante ; retourne la version d'origine.</summary>
    public static int Migrate(JsonObject document)
    {
        var from = ReadVersion(document);
        if (from > SessionDocument.CurrentSchemaVersion)
        {
            throw new UnsupportedSchemaVersionException(from);
        }

        var version = from;
        while (version < SessionDocument.CurrentSchemaVersion)
        {
            var step = Migrations.First(m => m.FromVersion == version);
            step.Migrate(document);
            version++;
        }

        return from;
    }
}
