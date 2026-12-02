using System.ComponentModel;
using System.Windows;
using MremoteLP.Core.Model;
using MremoteLP.Core.QuickConnect;
using MremoteLP.Protocols;

namespace MremoteLP.App.Services;

public interface ISessionTab : INotifyPropertyChanged
{
    Guid TabId { get; }

    Guid? SessionId { get; }

    string Title { get; }

    string? ColorHex { get; }

    ProtocolKind? Protocol { get; }

    IProtocolConnection? Connection { get; }

    ConnectionState State { get; }

    string StatusText { get; }

    TimeSpan? Latency { get; }

    Task ReconnectAsync(CancellationToken ct = default);
}

public interface ITabService
{
    FrameworkElement HostView { get; }

    IReadOnlyList<ISessionTab> Tabs { get; }

    ISessionTab? ActiveTab { get; }

    event EventHandler? TabsChanged;

    event EventHandler? ActiveTabChanged;

    Task<ISessionTab?> OpenAsync(SessionNode session, CancellationToken ct = default);

    Task<ISessionTab?> OpenAdHocAsync(QuickConnectRequest request, CancellationToken ct = default);

    ISessionTab OpenToolTab(string title, FrameworkElement content, string? colorHex = null, Func<ValueTask>? onClosed = null);

    void Activate(ISessionTab tab);

    void ActivateNext(bool backwards = false);

    Task CloseAsync(ISessionTab tab);

    Task CloseActiveAsync();

    Task<ISessionTab?> ReopenLastClosedAsync();

    Task DetachAsync(ISessionTab tab);

    Task RestoreAsync(IEnumerable<Guid> sessionIds, CancellationToken ct = default);

    IReadOnlyList<Guid> GetOpenSessionIds();

    Task CloseAllAsync(TimeSpan timeout);
}
