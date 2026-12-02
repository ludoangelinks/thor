using System.Text.Json.Serialization;

namespace MremoteLP.Core.Model;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(FolderNode), "folder")]
[JsonDerivedType(typeof(SessionNode), "session")]
public abstract class TreeNode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public ConnectionSettings Settings { get; set; } = new();

    /// <summary>Identifiant d'icône (non hérité) ; null = icône par défaut. Valeur inconnue conservée.</summary>
    public string? Icon { get; set; }

    [JsonIgnore]
    public FolderNode? Parent { get; set; }
}

public sealed class FolderNode : TreeNode
{
    public bool IsExpanded { get; set; } = true;
    public List<TreeNode> Children { get; set; } = [];
}

public sealed class SessionNode : TreeNode
{
    public ProtocolKind Protocol { get; set; }
    public string Host { get; set; } = "";
    public bool IsFavorite { get; set; }
    public string? Notes { get; set; }
    public List<TunnelDefinition> Tunnels { get; set; } = [];
    public DateTimeOffset? LastConnectedUtc { get; set; }
}
