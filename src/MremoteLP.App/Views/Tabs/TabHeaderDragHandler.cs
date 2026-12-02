using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MremoteLP.App.ViewModels.Tabs;

namespace MremoteLP.App.Views.Tabs;

/// <summary>Réorganisation des onglets par glisser-déposer des en-têtes.</summary>
public sealed class TabHeaderDragHandler
{
    private readonly TabControl _control;
    private readonly ObservableCollection<SessionTabViewModel> _items;
    private Point _start;
    private SessionTabViewModel? _dragged;

    public TabHeaderDragHandler(TabControl control, ObservableCollection<SessionTabViewModel> items)
    {
        _control = control;
        _items = items;
        control.AllowDrop = true;
        control.PreviewMouseLeftButtonDown += OnMouseDown;
        control.PreviewMouseMove += OnMouseMove;
        control.DragOver += OnDragOver;
        control.Drop += OnDrop;
    }

    private SessionTabViewModel? TabAt(object? source) =>
        source is DependencyObject d && ItemsControl.ContainerFromElement(_control, d) is TabItem item
            ? item.DataContext as SessionTabViewModel
            : null;

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _start = e.GetPosition(null);
        _dragged = TabAt(e.OriginalSource);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragged is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var delta = e.GetPosition(null) - _start;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var dragged = _dragged;
        _dragged = null;
        DragDrop.DoDragDrop(_control, new DataObject(typeof(SessionTabViewModel), dragged), DragDropEffects.Move);
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(SessionTabViewModel)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(SessionTabViewModel)) is not SessionTabViewModel dragged
            || TabAt(e.OriginalSource) is not { } target
            || ReferenceEquals(dragged, target))
        {
            return;
        }

        var from = _items.IndexOf(dragged);
        var to = _items.IndexOf(target);
        if (from >= 0 && to >= 0)
        {
            _items.Move(from, to);
            _control.SelectedItem = dragged;
        }

        e.Handled = true;
    }
}
