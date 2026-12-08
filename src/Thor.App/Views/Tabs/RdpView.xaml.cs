using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Media;
using Thor.App.ViewModels.Tabs;
using Thor.Core.Logging;

namespace Thor.App.Views.Tabs;

/// <summary>Session RDP : ActiveX dans un WindowsFormsHost (airspace : aucune surcouche WPF au-dessus).</summary>
public partial class RdpView : UserControl
{
    private WindowsFormsHost? _host;
    private bool _initializing;

    public RdpView()
    {
        InitializeComponent();
        Loaded += (_, _) => _ = TryInitAsync();
        IsVisibleChanged += (_, _) => _ = TryInitAsync();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is RdpTabViewModel old)
            {
                old.PropertyChanged -= OnTabChanged;
                old.ContentFocusRequested -= OnFocusRequested;
                if (e.NewValue is RdpTabViewModel)
                {
                    // onglet retiré de la liste avant sa fermeture : l'hôte est libéré à « Closed »
                    old.Closed -= OnTabClosed;
                }
            }

            if (e.NewValue is RdpTabViewModel now)
            {
                now.PropertyChanged += OnTabChanged;
                now.Closed += OnTabClosed;
                now.ContentFocusRequested += OnFocusRequested;
            }
        };
    }

    private RdpTabViewModel? Tab => DataContext as RdpTabViewModel;

    private async Task TryInitAsync()
    {
        if (_host is not null || _initializing || !IsLoaded || !IsVisible || Tab is not { } tab)
        {
            return;
        }

        _initializing = true;
        try
        {
            var control = tab.Rdp.HostControl;
            control.BackColor = System.Drawing.Color.FromArgb(32, 32, 32);
            var host = new WindowsFormsHost { Child = control, Background = System.Windows.Media.Brushes.Transparent };
            _host = host;
            host.SizeChanged += (_, _) => NotifySize();
            ContentHost.Children.Add(host);
            await WaitForHandleAsync(host, control);
            NotifySize();
            UpdateHostVisibility();
            await tab.StartAsync();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Initialisation de l'hôte RDP impossible", ex);
        }
        finally
        {
            _initializing = false;
        }
    }

    private static async Task WaitForHandleAsync(WindowsFormsHost host, System.Windows.Forms.Control control)
    {
        if (!host.IsLoaded)
        {
            var loaded = new TaskCompletionSource();
            RoutedEventHandler handler = (_, _) => loaded.TrySetResult();
            host.Loaded += handler;
            await loaded.Task;
            host.Loaded -= handler;
        }

        if (!control.IsHandleCreated)
        {
            var created = new TaskCompletionSource();
            EventHandler handler = (_, _) => created.TrySetResult();
            control.HandleCreated += handler;
            if (!control.IsHandleCreated)
            {
                await created.Task.WaitAsync(TimeSpan.FromSeconds(10));
            }

            control.HandleCreated -= handler;
        }
    }

    private void NotifySize()
    {
        if (_host is null || Tab is not { } tab || _host.ActualWidth < 1 || _host.ActualHeight < 1)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        tab.Rdp.NotifyHostResized((int)(_host.ActualWidth * dpi.DpiScaleX), (int)(_host.ActualHeight * dpi.DpiScaleY));
    }

    private void OnTabChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RdpTabViewModel.HostHidden) or nameof(RdpTabViewModel.State))
        {
            UpdateHostVisibility();
        }
    }

    // le contrôle ActiveX se peint en blanc hors session : masqué tant que la session n'est pas établie
    private void UpdateHostVisibility()
    {
        if (_host is not null && Tab is { } tab)
        {
            var show = !tab.HostHidden && tab.State == Thor.Protocols.ConnectionState.Connected;
            _host.Visibility = show ? Visibility.Visible : Visibility.Hidden;
        }
    }

    private void OnFocusRequested(object? sender, EventArgs e)
    {
        if (_host is not null && Tab is { } tab)
        {
            _host.Focus();
            tab.Rdp.HostControl.Focus();
        }
    }

    private void OnTabClosed(object? sender, EventArgs e)
    {
        if (sender is RdpTabViewModel closed)
        {
            closed.Closed -= OnTabClosed;
        }

        if (_host is null)
        {
            return;
        }

        ContentHost.Children.Remove(_host);
        _host.Child = null;
        _host.Dispose();
        _host = null;
    }

    private async void OnReconnect(object sender, RoutedEventArgs e)
    {
        if (Tab is { } tab)
        {
            await tab.ReconnectAsync();
        }
    }

    private void OnCancelConnect(object sender, RoutedEventArgs e) => Tab?.CancelConnect();
}
