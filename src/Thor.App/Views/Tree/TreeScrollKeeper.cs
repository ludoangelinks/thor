using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Thor.App.ViewModels.Tree;

namespace Thor.App.Views.Tree;

/// <summary>Garde la position de défilement de l'arbre quand il est reconstruit (création, déplacement…).</summary>
internal sealed class TreeScrollKeeper
{
    private readonly TreeView _tree;
    private double? _offset;

    public TreeScrollKeeper(TreeView tree, SessionTreeViewModel viewModel)
    {
        _tree = tree;
        viewModel.Rebuilding += Save;
        viewModel.Rebuilt += Restore;
    }

    private void Save() => _offset = FindViewer(_tree)?.VerticalOffset;

    private void Restore()
    {
        if (_offset is not { } offset)
        {
            return;
        }

        _offset = null;
        _tree.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => FindViewer(_tree)?.ScrollToVerticalOffset(offset));
    }

    private static ScrollViewer? FindViewer(System.Windows.DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? FindViewer(child)) is { } viewer)
            {
                return viewer;
            }
        }

        return null;
    }
}
