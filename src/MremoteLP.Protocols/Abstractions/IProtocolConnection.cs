using MremoteLP.Core.Inheritance;
using MremoteLP.Core.Model;

namespace MremoteLP.Protocols;

public enum ConnectionState { Disconnected, Connecting, Connected, Disconnecting, Failed }

public sealed class ConnectionStateChangedEventArgs(ConnectionState oldState, ConnectionState newState, string? message) : EventArgs
{
    public ConnectionState OldState { get; } = oldState;
    public ConnectionState NewState { get; } = newState;
    public string? Message { get; } = message;
}

public interface IProtocolConnection : IAsyncDisposable
{
    Guid ConnectionId { get; }

    ProtocolKind Protocol { get; }

    ResolvedSession Session { get; }

    ConnectionState State { get; }

    string? LastError { get; }

    event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    Task ConnectAsync(CancellationToken ct);

    Task DisconnectAsync();
}
