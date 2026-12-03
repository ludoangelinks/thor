using System.Globalization;
using System.Text;
using Thor.Core.Model;

namespace Thor.Core.Persistence;

/// <summary>Opérations sur l'arbre (thread UI). Les index sont des positions dans la liste Children.</summary>
public static class SessionTreeOperations
{
    public static void Add(FolderNode parent, TreeNode node, int? index = null)
    {
        if (node is FolderNode folder && (ReferenceEquals(folder, parent) || IsDescendant(parent, folder)))
        {
            throw new InvalidOperationException("Impossible d'ajouter un dossier dans lui-même.");
        }

        node.Parent?.Children.Remove(node);
        var at = Math.Clamp(index ?? parent.Children.Count, 0, parent.Children.Count);
        parent.Children.Insert(at, node);
        node.Parent = parent;
    }

    public static bool CanMove(TreeNode node, FolderNode newParent) =>
        node.Parent is not null
        && !ReferenceEquals(node, newParent)
        && !(node is FolderNode folder && IsDescendant(newParent, folder));

    /// <summary>index = position d'insertion dans newParent.Children avant retrait du nœud.</summary>
    public static void Move(TreeNode node, FolderNode newParent, int index)
    {
        if (!CanMove(node, newParent))
        {
            throw new InvalidOperationException("Déplacement impossible.");
        }

        var oldParent = node.Parent!;
        var oldIndex = oldParent.Children.IndexOf(node);
        oldParent.Children.RemoveAt(oldIndex);
        if (ReferenceEquals(oldParent, newParent) && oldIndex < index)
        {
            index--;
        }

        index = Math.Clamp(index, 0, newParent.Children.Count);
        newParent.Children.Insert(index, node);
        node.Parent = newParent;
    }

    public static void Remove(TreeNode node)
    {
        if (node.Parent is null)
        {
            throw new InvalidOperationException("La racine ne peut pas être supprimée.");
        }

        node.Parent.Children.Remove(node);
        node.Parent = null;
    }

    public static SessionNode DuplicateSession(SessionNode source)
    {
        var parent = source.Parent ?? throw new InvalidOperationException("La session n'est rattachée à aucun dossier.");
        var copy = new SessionNode
        {
            Id = Guid.NewGuid(),
            Name = source.Name + " (copie)",
            Settings = source.Settings.Clone(),
            Protocol = source.Protocol,
            Host = source.Host,
            IsFavorite = false,
            Notes = source.Notes,
            Icon = source.Icon,
            LastConnectedUtc = null,
            Tunnels = [.. source.Tunnels.Select(t => new TunnelDefinition
            {
                Id = Guid.NewGuid(),
                Kind = t.Kind,
                BindAddress = t.BindAddress,
                BindPort = t.BindPort,
                DestinationHost = t.DestinationHost,
                DestinationPort = t.DestinationPort,
                AutoStart = t.AutoStart,
                Description = t.Description,
            })],
        };
        Add(parent, copy, parent.Children.IndexOf(source) + 1);
        return copy;
    }

    public static IReadOnlyList<SessionNode> Search(SessionDocument doc, string query, bool favoritesOnly = false)
    {
        var terms = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var result = new List<SessionNode>();
        foreach (var session in doc.EnumerateSessions())
        {
            if (favoritesOnly && !IsInFavorites(session))
            {
                continue;
            }

            var haystack = Normalize($"{session.Name} {session.Host} {session.Notes} {FolderPath(session)}");
            if (terms.All(haystack.Contains))
            {
                result.Add(session);
            }
        }

        return result;
    }

    /// <summary>Favori lui-même ou rangé dans un dossier favori.</summary>
    public static bool IsInFavorites(TreeNode node)
    {
        for (TreeNode? current = node; current is not null; current = current.Parent)
        {
            if (current.IsFavorite)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Dossiers favoris, dans l'ordre de l'arbre, dont le nom ou le chemin contient tous les mots de la requête.</summary>
    public static IReadOnlyList<FolderNode> FavoriteFolders(SessionDocument doc, string query)
    {
        var terms = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var result = new List<FolderNode>();
        Collect(doc.Root);
        return result;

        void Collect(FolderNode folder)
        {
            foreach (var child in folder.Children.OfType<FolderNode>())
            {
                if (child.IsFavorite && terms.All(Normalize($"{child.Name} {FolderPath(child)}").Contains))
                {
                    result.Add(child);
                }

                Collect(child);
            }
        }
    }

    /// <summary>Noms des dossiers parents (hors racine) : une recherche sur le nom d'un client trouve ses sessions.</summary>
    private static string FolderPath(TreeNode node)
    {
        var names = new List<string>();
        for (var folder = node.Parent; folder?.Parent is not null; folder = folder.Parent)
        {
            names.Add(folder.Name);
        }

        return string.Join(' ', names);
    }

    internal static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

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

    private static bool IsDescendant(TreeNode candidate, FolderNode ancestor)
    {
        for (var current = candidate.Parent; current is not null; current = current.Parent)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }
}
