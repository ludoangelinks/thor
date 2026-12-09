using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Thor.App.ViewModels.Tree;

namespace Thor.App.Views.Tree;

/// <summary>Arbre des sessions (virtualisé) et liste plate de recherche.</summary>
public partial class SessionTreeView : UserControl
{
    private readonly TreeDragDropHandler _dragDrop;
    private readonly TreeScrollKeeper _scrollKeeper;

    public SessionTreeView(SessionTreeViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _dragDrop = new TreeDragDropHandler(Tree, viewModel);
        _scrollKeeper = new TreeScrollKeeper(Tree, viewModel);
    }

    private SessionTreeViewModel Vm => (SessionTreeViewModel)DataContext;

    public void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        Vm.Selected = e.NewValue as TreeNodeViewModel;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is { } window)
        {
            window.PreviewMouseLeftButtonDown -= OnWindowLeftButtonDown;
            window.PreviewMouseLeftButtonDown += OnWindowLeftButtonDown;
        }
    }

    private void OnWindowLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && !IsDescendantOfThis(source))
        {
            ClearSelection();
        }
    }

    private bool IsDescendantOfThis(DependencyObject source)
    {
        for (var current = source; current is not null; current = ParentOf(current))
        {
            if (ReferenceEquals(current, this))
            {
                return true;
            }
        }
        return false;
    }

    private static DependencyObject? ParentOf(DependencyObject node) =>
        node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);

    private void ClearSelection() => Vm.ClearMultiSelection();

    private void OnItemSelected(object sender, RoutedEventArgs e)
    {
        if (sender is TreeViewItem item && ReferenceEquals(e.OriginalSource, item))
        {
            (item.Template?.FindName("Bd", item) as FrameworkElement ?? item).BringIntoView();
        }
    }

    /// <summary>Conteneur du nœud (ses parents sont dépliés, donc générés) ; null s'il n'est pas encore affiché.</summary>
    private TreeViewItem? ContainerOf(TreeNodeViewModel node)
    {
        var path = new Stack<TreeNodeViewModel>();
        for (var current = node; current is not null; current = current.Parent)
        {
            path.Push(current);
        }

        ItemsControl parent = Tree;
        TreeViewItem? container = null;
        while (path.Count > 0)
        {
            container = parent.ItemContainerGenerator.ContainerFromItem(path.Pop()) as TreeViewItem;
            if (container is null)
            {
                return null;
            }

            parent = container;
        }

        return container;
    }

    private void OnTreeLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        if (TreeDragDropHandler.NodeAt(source) is not { } node)
        {
            if (!IsInside<ScrollBar>(source))
            {
                Vm.ClearSelected();
            }
            return;
        }

        switch (Keyboard.Modifiers)
        {
            case ModifierKeys.Control:
                Vm.ToggleMultiSelection(node);
                e.Handled = true;
                break;
            case ModifierKeys.Shift:
                Vm.SelectRange(node);
                e.Handled = true;
                break;
            default:
                if (!IsInside<ToggleButton>(source))
                {
                    Vm.ClearMultiSelection();
                }
                break;
        }
    }

    private static bool IsInside<T>(DependencyObject? source) where T : DependencyObject
    {
        for (; source is not null and not TreeViewItem; source = VisualTreeHelper.GetParent(source))
        {
            if (source is T)
            {
                return true;
            }
        }
        return false;
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && TreeDragDropHandler.NodeAt(source) is { IsFolder: false } node)
        {
            _ = Vm.ConnectAsync(node);
            e.Handled = true;
        }
    }

    private void OnRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && TreeDragDropHandler.NodeAt(source) is { } node)
        {
            if (!node.IsMultiSelected)
            {
                Vm.ClearMultiSelection();
            }

            node.IsSelected = true;
            Vm.Selected = node;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox)
        {
            if (!ReferenceEquals(e.OriginalSource, SearchBox) && !SearchBox.IsAncestorOf((DependencyObject)e.OriginalSource))
            {
                return;
            }

            if (e.Key == Key.Down && Vm.Selected is { } selected && ContainerOf(selected) is { } container)
            {
                container.Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && Vm.Search.IsActive && Vm.Selected is { } target)
            {
                if (target.IsFolder)
                {
                    Vm.OpenFolder(target);
                }
                else
                {
                    _ = Vm.ConnectAsync(target);
                }

                e.Handled = true;
            }

            return;
        }

        var node = Vm.Selected;
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        switch (e.Key)
        {
            case Key.Escape when Vm.MultiSelection.Count > 0:
                Vm.ClearMultiSelection();
                break;
            case Key.Enter when node is { IsFolder: true } && Vm.Search.IsActive:
                Vm.OpenFolder(node);
                break;
            case Key.Enter when node is { IsFolder: false }:
                _ = Vm.ConnectAsync(node);
                break;
            case Key.F2:
                _ = Vm.RenameAsync(node);
                break;
            case Key.Delete:
                _ = Vm.DeleteAsync(node);
                break;
            case Key.D when ctrl:
                _ = Vm.DuplicateAsync(node);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnMenuConnect(object sender, RoutedEventArgs e) => _ = Vm.ConnectAsync(Vm.Selected);

    private void OnMenuEdit(object sender, RoutedEventArgs e) => _ = Vm.EditAsync(Vm.Selected);

    private void OnMenuRename(object sender, RoutedEventArgs e) => _ = Vm.RenameAsync(Vm.Selected);

    private void OnMenuDuplicate(object sender, RoutedEventArgs e) => _ = Vm.DuplicateAsync(Vm.Selected);

    private void OnMenuFavorite(object sender, RoutedEventArgs e) => _ = Vm.ToggleFavoriteAsync(Vm.Selected);

    private void OnMenuColor(object sender, RoutedEventArgs e) =>
        _ = Vm.SetColorAsync(Vm.Selected, (sender as MenuItem)?.Tag as string);

    private void OnMenuIcon(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        _ = Vm.SetIconAsync(Vm.Selected, (sender as MenuItem)?.Tag as string);
    }

    private void OnMenuNewSession(object sender, RoutedEventArgs e) => _ = Vm.NewSessionAsync();

    private void OnMenuNewFolder(object sender, RoutedEventArgs e) => _ = Vm.NewFolderAsync();

    private void OnMenuNewSessionAtRoot(object sender, RoutedEventArgs e) => _ = Vm.NewSessionAtRootAsync();

    private void OnMenuNewFolderAtRoot(object sender, RoutedEventArgs e) => _ = Vm.NewFolderAtRootAsync();

    private void OnMenuDelete(object sender, RoutedEventArgs e) => _ = Vm.DeleteAsync(Vm.Selected);

    private void OnMenuSortAscending(object sender, RoutedEventArgs e) => _ = Vm.SortAsync(Vm.Selected, descending: false);

    private void OnMenuSortDescending(object sender, RoutedEventArgs e) => _ = Vm.SortAsync(Vm.Selected, descending: true);

    private void OnMenuSortRootAscending(object sender, RoutedEventArgs e) => _ = Vm.SortAsync(null, descending: false);

    private void OnMenuSortRootDescending(object sender, RoutedEventArgs e) => _ = Vm.SortAsync(null, descending: true);

    private void OnMenuExpandAll(object sender, RoutedEventArgs e) => Vm.SetAllExpanded(true);

    private void OnMenuCollapseAll(object sender, RoutedEventArgs e) => Vm.SetAllExpanded(false);
}
