using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MremoteLP.App.ViewModels.Tree;
using MremoteLP.Core.Model;

namespace MremoteLP.App.Views.Tree;

/// <summary>Glisser-déposer des sessions et dossiers dans l'arbre (déplacement via SessionTreeOperations.Move).</summary>
public sealed class TreeDragDropHandler
{
    private readonly TreeView _tree;
    private readonly SessionTreeViewModel _viewModel;
    private Point _start;
    private TreeNodeViewModel? _dragged;

    public TreeDragDropHandler(TreeView tree, SessionTreeViewModel viewModel)
    {
        _tree = tree;
        _viewModel = viewModel;
        tree.AllowDrop = true;
        tree.PreviewMouseLeftButtonDown += OnMouseDown;
        tree.PreviewMouseMove += OnMouseMove;
        tree.DragOver += OnDragOver;
        tree.Drop += OnDrop;
    }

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
        _start = e.GetPosition(null);
        _dragged = NodeAt(e.OriginalSource as DependencyObject);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragged is null)
        {
            return;
        }

        var delta = e.GetPosition(null) - _start;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var node = _dragged;
        _dragged = null;
        DragDrop.DoDragDrop(_tree, new DataObject(typeof(TreeNodeViewModel), node), DragDropEffects.Move);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        var target = ResolveTarget(e, out var node);
        e.Effects = target is not null && node is not null && SessionTreeOperations_CanMove(node, target.Value.Parent)
            ? DragDropEffects.Move
            : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        var target = ResolveTarget(e, out var node);
        e.Handled = true;
        if (target is not null && node is not null && SessionTreeOperations_CanMove(node, target.Value.Parent))
        {
            await _viewModel.MoveAsync(node, target.Value.Parent, target.Value.Index);
        }
    }

    private static bool SessionTreeOperations_CanMove(TreeNode node, FolderNode parent) =>
        MremoteLP.Core.Persistence.SessionTreeOperations.CanMove(node, parent);

    private (FolderNode Parent, int Index)? ResolveTarget(DragEventArgs e, out TreeNode? dragged)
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
            return root is null ? null : (root, root.Children.Count);
        }

        if (target.Node is FolderNode folder)
        {
            return (folder, folder.Children.Count);
        }

        var parent = target.Node.Parent;
        if (parent is null)
        {
            return null;
        }

        var lowerHalf = e.GetPosition(item).Y > item.ActualHeight / 2;
        return (parent, parent.Children.IndexOf(target.Node) + (lowerHalf ? 1 : 0));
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
