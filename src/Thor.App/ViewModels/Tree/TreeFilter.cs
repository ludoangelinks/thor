namespace Thor.App.ViewModels.Tree;

/// <summary>
/// Filtre de l'arbre façon mRemoteNG : seuls restent les nœuds trouvés, leurs dossiers parents (dépliés)
/// et le contenu des dossiers trouvés.
/// </summary>
public static class TreeFilter
{
    /// <summary>Applique le filtre et rend le premier nœud trouvé dans l'ordre de l'arbre (sessions d'abord).</summary>
    public static TreeNodeViewModel? Apply(IReadOnlyList<TreeNodeViewModel> roots, IReadOnlyCollection<TreeNodeViewModel>? matches)
    {
        if (matches is null)
        {
            foreach (var node in Flatten(roots))
            {
                node.ApplyFilter(false, null);
            }

            return null;
        }

        var found = matches.ToHashSet();
        var visible = new HashSet<TreeNodeViewModel>();
        var opened = new HashSet<TreeNodeViewModel>();
        foreach (var match in found)
        {
            visible.UnionWith(Flatten([match]));
            for (var parent = match.Parent; parent is not null; parent = parent.Parent)
            {
                visible.Add(parent);
                opened.Add(parent);
            }
        }

        var ordered = Flatten(roots).ToList();
        foreach (var node in ordered)
        {
            node.ApplyFilter(!visible.Contains(node), node.IsFolder ? opened.Contains(node) : null);
        }

        return ordered.FirstOrDefault(n => !n.IsFolder && found.Contains(n)) ?? ordered.FirstOrDefault(found.Contains);
    }

    private static IEnumerable<TreeNodeViewModel> Flatten(IEnumerable<TreeNodeViewModel> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;
            foreach (var child in Flatten(node.Children))
            {
                yield return child;
            }
        }
    }
}
