using Microsoft.Web.WebView2.Core;

namespace Thor.App.ViewModels.Tabs;

/// <summary>
/// Fenêtre demandée par une page (window.open, formulaire target=_blank) : le popup doit fournir sa propre vue comme
/// NewWindow, sans renaviguer, sinon une fenêtre écrite par script (about:blank) ou ouverte par POST reste vide.
/// Le report doit toujours être terminé, sinon la page d'origine reste bloquée.
/// </summary>
public sealed class PendingWebPopup
{
    private readonly CoreWebView2NewWindowRequestedEventArgs _args;
    private readonly CoreWebView2Deferral _deferral;
    private bool _done;

    public PendingWebPopup(CoreWebView2NewWindowRequestedEventArgs args)
    {
        _args = args;
        _deferral = args.GetDeferral();
    }

    public void Adopt(CoreWebView2 view)
    {
        if (_done)
        {
            return;
        }

        _done = true;
        _args.NewWindow = view;
        _deferral.Complete();
    }

    public void Abandon()
    {
        if (_done)
        {
            return;
        }

        _done = true;
        _args.Handled = true;
        _deferral.Complete();
    }
}
