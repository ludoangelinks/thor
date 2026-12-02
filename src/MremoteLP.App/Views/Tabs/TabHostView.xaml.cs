using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MremoteLP.App.Services.Tabs;
using MremoteLP.App.ViewModels.Tabs;
using MremoteLP.Core.Logging;

namespace MremoteLP.App.Views.Tabs;

/// <summary>Zone d'onglets : en-têtes réorganisables et vues conservées vivantes (une seule visible).</summary>
public partial class TabHostView : UserControl
{
    private readonly TabService _service;
    private readonly TabHeaderDragHandler _drag;

    public TabHostView(TabService service)
    {
        _service = service;
        InitializeComponent();
        TabStrip.ItemsSource = service.Items;
        Contents.ItemTemplateSelector = new TabContentTemplateSelector();
        Contents.ItemsSource = service.Items;
        _drag = new TabHeaderDragHandler(TabStrip, service.Items);
        service.Items.CollectionChanged += (_, _) => EmptyText.Visibility = service.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        service.ActiveTabChanged += (_, _) =>
        {
            if (service.ActiveTab is SessionTabViewModel vm && !ReferenceEquals(TabStrip.SelectedItem, vm))
            {
                TabStrip.SelectedItem = vm;
            }
        };
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource == TabStrip && TabStrip.SelectedItem is SessionTabViewModel vm && !ReferenceEquals(_service.ActiveTab, vm))
        {
            _service.Activate(vm);
        }
    }

    private static SessionTabViewModel? TabOf(object sender) => (sender as FrameworkElement)?.DataContext as SessionTabViewModel;

    private static async void Run(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Action d'onglet en échec", ex);
        }
    }

    private void OnHeaderMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && TabOf(sender) is { } tab)
        {
            Run(() => _service.CloseAsync(tab));
            e.Handled = true;
        }
    }

    private void OnReconnect(object sender, RoutedEventArgs e)
    {
        if (TabOf(sender) is { } tab)
        {
            Run(() => tab.ReconnectAsync());
        }
    }

    private void OnDuplicate(object sender, RoutedEventArgs e)
    {
        if (TabOf(sender) is { } tab)
        {
            Run(() => _service.DuplicateAsync(tab));
        }
    }

    private void OnDetach(object sender, RoutedEventArgs e)
    {
        if (TabOf(sender) is { } tab)
        {
            Run(() => _service.DetachAsync(tab));
        }
    }

    private void OnOpenSftp(object sender, RoutedEventArgs e)
    {
        if (TabOf(sender) is { } tab)
        {
            Run(() => _service.OpenSftpAsync(tab));
        }
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        if (TabOf(sender) is { } tab)
        {
            Run(() => _service.CloseAsync(tab));
        }
    }
}
