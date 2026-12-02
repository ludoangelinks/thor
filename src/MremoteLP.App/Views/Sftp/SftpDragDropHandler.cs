using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MremoteLP.App.ViewModels.Sftp;

namespace MremoteLP.App.Views.Sftp;

/// <summary>Dépôt depuis l'Explorateur (envoi) et glisser vers l'Explorateur (téléchargement préalable).</summary>
public sealed class SftpDragDropHandler(ListBox list, SftpBrowserViewModel viewModel)
{
    private Point? _dragStart;
    private bool _dragging;

    public void Attach()
    {
        list.AllowDrop = true;
        list.DragOver += OnDragOver;
        list.Drop += OnDrop;
        list.PreviewMouseLeftButtonDown += (_, e) =>
            _dragStart = FindItem(e.OriginalSource as DependencyObject) is null ? null : e.GetPosition(list);
        list.PreviewMouseLeftButtonUp += (_, _) => _dragStart = null;
        list.PreviewMouseMove += OnMouseMove;
    }

    private static ListBoxItem? FindItem(DependencyObject? source)
    {
        while (source is not null and not ListBoxItem)
        {
            source = VisualTreeHelper.GetParent(source);
        }

        return source as ListBoxItem;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = !_dragging && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (_dragging || e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
        {
            return;
        }

        viewModel.Upload(paths.Where(p => File.Exists(p) || Directory.Exists(p)));
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is not { } start || _dragging || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(list);
        if (Math.Abs(position.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(position.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _dragStart = null;
        _ = BeginDragAsync();
    }

    private async Task BeginDragAsync()
    {
        _dragging = true;
        try
        {
            var files = await viewModel.PrepareDragFilesAsync(viewModel.Selection);
            if (files is null || Mouse.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            var data = new DataObject(DataFormats.FileDrop, files.ToArray());
            DragDrop.DoDragDrop(list, data, DragDropEffects.Copy);
        }
        finally
        {
            _dragging = false;
        }
    }
}
