using CommunityToolkit.Mvvm.ComponentModel;
using Thor.Core.Inheritance;
using Thor.Core.QuickConnect;
using Thor.Protocols;

namespace Thor.App.ViewModels.Tabs;

/// <summary>Onglet Web ; un popup partage la connexion (garde de certificat) de son onglet d'origine.</summary>
public sealed partial class WebTabViewModel : SessionTabViewModel
{
    [ObservableProperty]
    private string _addressText = string.Empty;

    public WebTabViewModel(ResolvedSession resolved, IWebConnection connection, Guid? sessionId, QuickConnectRequest? adHoc)
        : base(resolved.Name, resolved, connection, sessionId, adHoc)
    {
        Web = connection;
    }

    private WebTabViewModel(WebTabViewModel owner, Uri initialUri, PendingWebPopup? pending)
        : base(owner.Title, owner.Resolved, null, null, null, owner.ColorHex)
    {
        Pending = pending;
        Web = owner.Web;
        Owner = owner;
        CurrentUri = initialUri;
        AddressText = initialUri.ToString();
    }

    public IWebConnection Web { get; }

    public WebTabViewModel? Owner { get; }

    public bool IsPopup => Owner is not null;

    /// <summary>Fenêtre de la page d'origine à adopter à la création de la vue (au lieu de naviguer).</summary>
    public PendingWebPopup? Pending { get; set; }

    /// <summary>Dernière URL affichée (renavigation après détachement).</summary>
    public Uri? CurrentUri { get; set; }

    public static WebTabViewModel CreatePopup(WebTabViewModel owner, Uri uri, PendingWebPopup? pending = null) => new(owner, uri, pending);
}
