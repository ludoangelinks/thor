using Thor.Core.Model;
using Thor.Core.Persistence;

namespace Thor.Tests.Persistence;

public class SessionTreeSorterTests
{
    private static FolderNode Tree()
    {
        var root = new FolderNode { Name = "racine" };
        SessionTreeOperations.Add(root, new SessionNode { Name = "srv10" });
        SessionTreeOperations.Add(root, new FolderNode { Name = "zeta" });
        SessionTreeOperations.Add(root, new SessionNode { Name = "Alpha" });
        SessionTreeOperations.Add(root, new SessionNode { Name = "srv2" });
        var sub = new FolderNode { Name = "Beta" };
        SessionTreeOperations.Add(root, sub);
        SessionTreeOperations.Add(sub, new SessionNode { Name = "b" });
        SessionTreeOperations.Add(sub, new SessionNode { Name = "A" });
        return root;
    }

    private static string[] Names(FolderNode folder) => [.. folder.Children.Select(c => c.Name!)];

    [Fact]
    public void Tri_A_Z_dossiers_d_abord_ordre_naturel_et_recursif()
    {
        var root = Tree();
        SessionTreeSorter.Sort(root, descending: false);
        Assert.Equal(["Beta", "zeta", "Alpha", "srv2", "srv10"], Names(root));
        Assert.Equal(["A", "b"], Names((FolderNode)root.Children[0]));
    }

    [Fact]
    public void Tri_Z_A_dossiers_d_abord()
    {
        var root = Tree();
        SessionTreeSorter.Sort(root, descending: true);
        Assert.Equal(["zeta", "Beta", "srv10", "srv2", "Alpha"], Names(root));
        Assert.Equal(["b", "A"], Names((FolderNode)root.Children[1]));
    }

    [Fact]
    public void Tri_conserve_le_parent_des_noeuds()
    {
        var root = Tree();
        SessionTreeSorter.Sort(root, descending: false);
        Assert.All(root.Children, c => Assert.Same(root, c.Parent));
    }
}
