using MremoteLP.Core.Model;
using Renci.SshNet;

namespace MremoteLP.Protocols;

public record ActiveTunnel(
    Guid Id,
    Guid OwnerConnectionId,
    string OwnerName,
    TunnelKind Kind,
    string BindAddress,
    int BindPort,
    string? DestinationHost,
    int? DestinationPort,
    DateTimeOffset StartedAt,
    bool IsJumpHop)
{
    public string Display => Kind switch
    {
        TunnelKind.Local => $"-L {BindAddress}:{BindPort} → {DestinationHost}:{DestinationPort}",
        TunnelKind.Remote => $"-R {BindAddress}:{BindPort} → {DestinationHost}:{DestinationPort}",
        _ => $"-D {BindAddress}:{BindPort}",
    };
}

public sealed class JumpChainLease(string localHost, int localPort, Func<ValueTask> release) : IAsyncDisposable
{
    private int _released;

    public string LocalHost { get; } = localHost;

    public int LocalPort { get; } = localPort;

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            await release().ConfigureAwait(false);
        }
    }
}

public interface ITunnelManager
{
    IReadOnlyList<ActiveTunnel> ActiveTunnels { get; }

    event EventHandler? TunnelsChanged;

    Task<JumpChainLease> OpenJumpChainAsync(
        IReadOnlyList<Guid> jumpHostSessionIds,
        string targetHost,
        int targetPort,
        Guid ownerConnectionId,
        string ownerName,
        ConnectionContext context,
        CancellationToken ct = default);

    Task<ActiveTunnel> StartTunnelAsync(
        SshClient client,
        TunnelDefinition definition,
        Guid ownerConnectionId,
        string ownerName,
        CancellationToken ct = default);

    Task StopAsync(Guid tunnelId);

    Task StopAllForOwnerAsync(Guid ownerConnectionId);
}
