using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Thor.App.Composition;
using Thor.App.Services;
using Thor.App.Services.Tabs;
using Thor.App.ViewModels.Tabs;
using Thor.Core.Logging;
using Thor.Protocols;

namespace Thor.App.Views.Tabs;

/// <summary>Onglet Web : barre d'adresse + WebView2 sur l'environnement partagé.</summary>
public partial class WebBrowserView : UserControl
{
    private WebView2? _web;
    private WebView2MissingPanel? _missing;
    private bool _initializing;
    private bool _attached;
    private bool _certificateRejected;

    public WebBrowserView()
    {
        InitializeComponent();
        Loaded += (_, _) => _ = TryInitAsync();
        IsVisibleChanged += (_, _) => _ = TryInitAsync();
        Unloaded += (_, _) => Release();
    }

    private WebTabViewModel? Tab => DataContext as WebTabViewModel;

    private async Task TryInitAsync()
    {
        if (_web is not null || _missing is not null || _initializing || !IsLoaded || !IsVisible || Tab is not { } tab)
        {
            return;
        }

        _initializing = true;
        try
        {
            var env = await AppHost.Current.Get<IWebView2EnvironmentProvider>().GetEnvironmentAsync();
            var web = new WebView2();
            ContentHost.Children.Add(web);
            await web.EnsureCoreWebView2Async(env);
            _web = web;
            tab.PropertyChanged += OnTabChanged;
            tab.ContentFocusRequested += OnFocusRequested;
            if (!tab.IsPopup)
            {
                await tab.StartAsync();
            }

            tab.Web.CertificateRejected += OnCertificateRejected;
            await tab.Web.AttachAsync(web.CoreWebView2);
            web.CoreWebView2.NewWindowRequested += OnNewWindow;
            web.CoreWebView2.SourceChanged += (_, _) => OnSourceChanged();
            web.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
            web.CoreWebView2.PermissionRequested += OnPermissionRequested;
            _attached = true;
            if (tab.Pending is { } pending)
            {
                tab.Pending = null;
                pending.Adopt(web.CoreWebView2);
            }
            else
            {
                NavigateToCurrent();
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Initialisation de l'onglet Web impossible", ex);
            AbandonPending();
            ShowMissing(ex is WebView2RuntimeMissingException ? ex.Message : "Impossible d'initialiser la vue Web : " + ex.Message);
        }
        finally
        {
            _initializing = false;
        }
    }

    private void ShowMissing(string message)
    {
        Release();
        ContentHost.Children.Clear();
        _missing = new WebView2MissingPanel();
        _missing.SetDetail(message);
        ContentHost.Children.Add(_missing);
    }

    private void OnFocusRequested(object? sender, EventArgs e) => _web?.Focus();

    private void AbandonPending()
    {
        if (Tab is { Pending: { } pending } tab)
        {
            tab.Pending = null;
            pending.Abandon();
        }
    }

    private void Release()
    {
        AbandonPending();
        if (Tab is { } tab)
        {
            tab.PropertyChanged -= OnTabChanged;
            tab.Web.CertificateRejected -= OnCertificateRejected;
            tab.ContentFocusRequested -= OnFocusRequested;
        }

        _attached = false;
        if (_web is not null)
        {
            ContentHost.Children.Remove(_web);
            _web.Dispose();
            _web = null;
        }
    }

    private void NavigateToCurrent()
    {
        var uri = Tab?.CurrentUri ?? Tab?.Web.NavigationUri;
        if (uri is not null && _web?.CoreWebView2 is { } core)
        {
            core.Navigate(uri.ToString());
        }
    }

    private void OnTabChanged(object? sender, PropertyChangedEventArgs e)
    {
        // reconnexion réussie : renavigation vers la (nouvelle) URI de la connexion
        if (e.PropertyName == nameof(SessionTabViewModel.State) && _attached && Tab is { IsPopup: false, State: ConnectionState.Connected } tab)
        {
            tab.CurrentUri = null;
            NavigateToCurrent();
        }
    }

    private void OnSourceChanged()
    {
        if (Tab is { } tab && _web?.Source is { Scheme: "http" or "https" } source)
        {
            tab.CurrentUri = source;
            tab.AddressText = source.ToString();
        }
    }

    private void OnCertificateRejected(object? sender, EventArgs e) => _certificateRejected = true;

    /// <summary>Lecture du presse-papiers accordée sans invite : les consoles Web (vCenter, noVNC…) collent ainsi avec Ctrl+V.</summary>
    private static void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        if (e.PermissionKind == CoreWebView2PermissionKind.ClipboardRead)
        {
            e.State = CoreWebView2PermissionState.Allow;
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        var rejected = _certificateRejected;
        _certificateRejected = false;
        if (e.IsSuccess || _web?.CoreWebView2 is not { } core || !(rejected || IsCertificateError(e.WebErrorStatus)))
        {
            return;
        }

        core.NavigateToString(
            "<html><body style=\"background:#202020;color:#e0e0e0;font-family:Segoe UI;padding:32px\">" +
            "<h2>Certificat refusé</h2><p>La connexion a été interrompue : le certificat du serveur n'a pas été accepté " +
            "ou son empreinte a changé.</p><p>Utilisez « Actualiser » pour afficher de nouveau la vérification.</p></body></html>");
    }

    private static bool IsCertificateError(CoreWebView2WebErrorStatus status) =>
        status is CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect
            or CoreWebView2WebErrorStatus.CertificateExpired
            or CoreWebView2WebErrorStatus.ClientCertificateContainsErrors
            or CoreWebView2WebErrorStatus.CertificateRevoked
            or CoreWebView2WebErrorStatus.CertificateIsInvalid;

    private void OnNewWindow(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2NewWindowRequestedEventArgs e)
    {
        if (Tab is not { } tab || AppHost.Current.Get<ITabService>() is not TabService service)
        {
            e.Handled = true;
            return;
        }

        // la vue du popup est donnée à la page (NewWindow) : fenêtre écrite par script ou ouverte par POST (journal Sophos)
        var uri = Uri.TryCreate(e.Uri, UriKind.Absolute, out var parsed) ? parsed : new Uri("about:blank");
        service.OpenWebPopup(tab, uri, new PendingWebPopup(e));
    }

    private void OnBack(object sender, RoutedEventArgs e)
    {
        if (_web?.CoreWebView2 is { CanGoBack: true } core)
        {
            core.GoBack();
        }
    }

    private void OnReload(object sender, RoutedEventArgs e)
    {
        if (_web?.Source is { Scheme: "http" or "https" })
        {
            _web.CoreWebView2?.Reload();
            return;
        }

        NavigateToCurrent();
    }

    private void OnAddressKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _web?.CoreWebView2 is not { } core)
        {
            return;
        }

        var text = AddressBox.Text.Trim();
        if (text.Length > 0)
        {
            core.Navigate(text.Contains("://") ? text : "https://" + text);
        }

        e.Handled = true;
    }

    private void OnOpenExternal(object sender, RoutedEventArgs e)
    {
        if (Tab is not { } tab || (tab.CurrentUri ?? tab.Web.NavigationUri) is not { } uri)
        {
            return;
        }

        var builder = new UriBuilder(uri);
        if (uri.IsLoopback && !string.Equals(tab.Web.LogicalHost, uri.Host, StringComparison.OrdinalIgnoreCase))
        {
            builder.Host = tab.Web.LogicalHost;
            builder.Port = tab.Web.LogicalPort;
        }

        try
        {
            Process.Start(new ProcessStartInfo(builder.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Warn("Ouverture dans le navigateur impossible", ex);
        }
    }

    private async void OnReconnect(object sender, RoutedEventArgs e)
    {
        if (Tab is { } tab)
        {
            await (tab.IsPopup ? Task.CompletedTask : tab.ReconnectAsync());
        }
    }
}
