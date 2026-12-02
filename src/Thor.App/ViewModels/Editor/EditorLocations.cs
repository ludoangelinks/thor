using Thor.Core.Model;

namespace Thor.App.ViewModels.Editor;

/// <summary>Dossiers où créer un nœud, dans l'ordre de l'arbre : la racine puis chaque dossier avec son chemin.</summary>
internal static class EditorLocations
{
    public const string RootLabel = "(racine)";

    public static IReadOnlyList<Option<FolderNode>> Build(FolderNode root)
    {
        var list = new List<Option<FolderNode>> { new(root, RootLabel) };
        Add(root, string.Empty, list);
        return list;
    }

    private static void Add(FolderNode folder, string prefix, List<Option<FolderNode>> list)
    {
        foreach (var child in folder.Children.OfType<FolderNode>())
        {
            var path = prefix.Length == 0 ? child.Name : prefix + " › " + child.Name;
            list.Add(new Option<FolderNode>(child, path));
            Add(child, path, list);
        }
    }
}
