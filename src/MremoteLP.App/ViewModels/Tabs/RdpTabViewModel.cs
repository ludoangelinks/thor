using CommunityToolkit.Mvvm.ComponentModel;
using MremoteLP.Core.Inheritance;
using MremoteLP.Core.QuickConnect;
using MremoteLP.Protocols;

namespace MremoteLP.App.ViewModels.Tabs;

/// <summary>Onglet RDP : le WindowsFormsHost est créé et rempli par RdpView.</summary>
public sealed partial class RdpTabViewModel : SessionTabViewModel
{
    /// <summary>Masque l'hôte natif (airspace) pendant un overlay WPF.</summary>
    [ObservableProperty]
    private bool _hostHidden;

    public RdpTabViewModel(ResolvedSession resolved, IRdpConnection connection, Guid? sessionId, QuickConnectRequest? adHoc)
        : base(resolved.Name, resolved, connection, sessionId, adHoc)
    {
        Rdp = connection;
    }

    public IRdpConnection Rdp { get; }

    protected override void ApplyState(ConnectionState state, string? message)
    {
        var text = state == ConnectionState.Disconnected && string.IsNullOrEmpty(message) ? Rdp.LastDisconnectReason : message;
        base.ApplyState(state, text);
    }
}
