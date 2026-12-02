using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Thor.App.ViewModels.Tree;
using Thor.Core.Model;
using Thor.Core.Persistence;

namespace Thor.App.Views.Tree;

/// <summary>Glisser-déposer des sessions et dossiers dans l'arbre (déplacement via SessionTreeOperations.Move).</summary>
public sealed class TreeDragDropHandler
{
    /// <summary>Distance (px) et durée d'appui avant de démarrer un déplacement : un clic qui bouge un peu reste un clic.</summary>
    private const double DragDistance = 14;
    private static readonly TimeSpan DragDelay = TimeSpan.FromMilliseconds(180);

    private readonly TreeView _tree;
    private readonly SessionTreeViewModel _viewModel;
    private Point _start;
    private DateTime _pressedAt;
    private TreeNodeViewModel? _pressed;
    private TreeViewItem? _pressedItem;
    private TreeDropAdorner? _adorner;

    public TreeDragDropHandler(TreeView tree, SessionTreeViewModel viewModel)
    {
        _tree = tree;
        _viewModel = viewModel;
        tree.AllowDrop = true;
        tree.PreviewMouseLeftButtonDown += OnMouseDown;
        tree.PreviewMouseMove += OnMouseMove;
        tree.DragOver += OnDragOver;
        tree.DragLeave += OnDragLeave;
        tree.Drop += OnDrop;
    }

    private sealed record DropTarget(FolderNode Parent, int Index, DropPlacement Placement, Rect? Header, string Name);

    /// <summary>Nœud correspondant à l'élément visuel (remonte jusqu'à un conteneur d'item).</summary>
    public static TreeNodeViewModel? NodeAt(DependencyObject? source)
    {
        for (var d = source; d is not null; d = Parent(d))
        {
            if (d is TreeViewItem { DataContext: TreeNodeViewModel t })
            {
                return t;
            }

            if (d is ListBoxItem { DataContext: TreeNodeViewModel l })
            {
                return l;
            }
        }

        return null;
    }

    private static DependencyObject? Parent(DependencyObject d) =>
        d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);

    private static TreeViewItem? ItemAt(DependencyObject? source)
    {
        for (var d = source; d is not null; d = Parent(d))
        {
            if (d is TreeViewItem item)
            {
                return item;
            }
        }

        return null;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _start = e.GetPosition(_tree);
        _pressedAt = DateTime.UtcNow;
        _pressed = e.OriginalSource is System.Windows.Controls.Primitives.ScrollBar ? null : NodeAt(e.OriginalSource as DependencyObject);
        _pressedItem = ItemAt(e.OriginalSource as DependencyObject);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressed is null)
        {
            _pressed = null;
            return;
        }

        var delta = e.GetPosition(_tree) - _start;
        if (delta.Length < DragDistance || DateTime.UtcNow - _pressedAt < DragDelay)
        {
            return;
        }

        var node = _pressed;
        _pressed = null;
        var source = _pressedItem;
        if (source is not null)
        {
            source.Opacity = 0.45;
        }
        var layer = AdornerLayer.GetAdornerLayer(_tree);
        _adorner = new TreeDropAdorner(_tree);
        layer?.Add(_adorner);
        try
        {
            DragDrop.DoDragDrop(_tree, new DataObject(typeof(TreeNodeViewModel), node), DragDropEffects.Move);
        }
        finally
        {
            layer?.Remove(_adorner);
            _adorner = null;
            source?.ClearValue(UIElement.OpacityProperty);
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        var target = ResolveTarget(e, out var node);
        var allowed = target is not null && node is not null && SessionTreeOperations.CanMove(node, target.Parent);
        e.Effects = allowed ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;

        if (node is not null)
        {
            var label = !allowed ? $"Impossible de déplacer « {node.Name} » ici"
                : target!.Placement switch
                {
                    DropPlacement.Inside => $"Déplacer « {node.Name} » dans « {target.Name} »",
                    DropPlacement.Root => $"Déplacer « {node.Name} » à la racine",
                    DropPlacement.Before => $"Déplacer « {node.Name} » avant « {target.Name} »",
                    _ => $"Déplacer « {node.Name} » après « {target.Name} »",
                };
            _adorner?.Update(target?.Header, target?.Placement ?? DropPlacement.Root, label, allowed, e.GetPosition(_tree));
        }
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        var p = e.GetPosition(_tree);
        if (p.X < 0 || p.Y < 0 || p.X >= _tree.ActualWidth || p.Y >= _tree.ActualHeight)
        {
            _adorner?.Update(null, DropPlacement.Root, "", false, p);
        }
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        var target = ResolveTarget(e, out var node);
        e.Handled = true;
        if (target is not null && node is not null && SessionTreeOperations.CanMove(node, target.Parent))
        {
            await _viewModel.MoveAsync(node, target.Parent, target.Index);
        }
    }

    private DropTarget? ResolveTarget(DragEventArgs e, out TreeNode? dragged)
    {
        dragged = (e.Data.GetData(typeof(TreeNodeViewModel)) as TreeNodeViewModel)?.Node;
        if (dragged is null)
        {
            return null;
        }

        var item = ItemAt(_tree.InputHitTest(e.GetPosition(_tree)) as DependencyObject);
        if (item?.DataContext is not TreeNodeViewModel target)
        {
            var root = RootOf(dragged);
            return root is null ? null : new DropTarget(root, root.Children.Count, DropPlacement.Root, null, "");
        }

        var header = HeaderBounds(item);
        var y = e.GetPosition(_tree).Y - header.Top;
        var parent = target.Node.Parent;
        if (target.Node is FolderNode folder && (parent is null || (y > header.Height * 0.25 && y < header.Height * 0.75)))
        {
            return new DropTarget(folder, folder.Children.Count, DropPlacement.Inside, header, folder.Name);
        }

        if (parent is null)
        {
            return null;
        }

        var after = y > header.Height / 2;
        var index = parent.Children.IndexOf(target.Node) + (after ? 1 : 0);
        return new DropTarget(parent, index, after ? DropPlacement.After : DropPlacement.Before, header, target.Node.Name);
    }

    /// <summary>Ligne de l'élément seule (sans ses enfants dépliés), en coordonnées de l'arbre.</summary>
    private Rect HeaderBounds(TreeViewItem item)
    {
        var header = item.Template?.FindName("PART_Header", item) as FrameworkElement;
        FrameworkElement element = header is { ActualHeight: > 0 } ? header : item;
        var topLeft = element.TranslatePoint(new Point(0, 0), _tree);
        var height = element == item ? Math.Min(item.ActualHeight, 28) : element.ActualHeight;
        return new Rect(topLeft.X, topLeft.Y, element.ActualWidth, height);
    }

    private static FolderNode? RootOf(TreeNode node)
    {
        var current = node;
        while (current.Parent is not null)
        {
            current = current.Parent;
        }

        return current as FolderNode;
    }
}
