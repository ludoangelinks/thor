using System.Net.Sockets;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using Renci.SshNet;

namespace MremoteLP.Protocols;

/// <summary>Rebonds chaînés (bastions) et tunnels -L / -R / -D par session.</summary>
public sealed class TunnelManager : ITunnelManager
{
    private const string Loopback = "127.0.0.1";

    private sealed record Entry(ActiveTunnel Tunnel, SshClient Client, ForwardedPort Port);

    private readonly object _lock = new();
    private readonly List<Entry> _entries = [];

    public event EventHandler? TunnelsChanged;

    public IReadOnlyList<ActiveTunnel> ActiveTunnels
    {
        get
        {
            lock (_lock)
            {
                return _entries.Select(e => e.Tunnel).ToList();
            }
        }
    }

    public async Task<JumpChainLease> OpenJumpChainAsync(
        IReadOnlyList<Guid> jumpHostSessionIds, string targetHost, int targetPort, Guid ownerConnectionId, string ownerName,
        ConnectionContext context, CancellationToken ct = default)
    {
        if (jumpHostSessionIds.Count == 0)
        {
            return new JumpChainLease(targetHost, targetPort, () => ValueTask.CompletedTask);
        }

        var opened = new List<(Entry Forward, SshHandle Handle)>();
        try
        {
            var connectHost = string.Empty;
            var connectPort = 0;
            for (var i = 0; i < jumpHostSessionIds.Count; i++)
            {
                var hop = context.ResolveSession(jumpHostSessionIds[i])
                    ?? throw new InvalidOperationException("Un hôte de rebond de la chaîne est introuvable (session supprimée ?).");
                if (i == 0)
                {
                    connectHost = hop.Host;
                    connectPort = hop.Port;
                    var err = await TcpReachability.CheckAsync(hop.Host, hop.Port, TcpReachability.DefaultTimeout, ct).ConfigureAwait(false);
                    if (err is not null)
                    {
                        throw new SshConnectFailedException(err);
                    }
                }

                var handle = await SshClientFactory.ConnectHandleAsync(hop, connectHost, connectPort, context, ct).ConfigureAwait(false);
                var (destHost, destPort) = i + 1 < jumpHostSessionIds.Count
                    ? NextHop(context, jumpHostSessionIds[i + 1])
                    : (targetHost, targetPort);
                Entry forward;
                try
                {
                    forward = StartHop(handle.Client, destHost, destPort, ownerConnectionId, ownerName);
                }
                catch
                {
                    handle.Dispose();
                    throw;
                }

                opened.Add((forward, handle));
                connectHost = Loopback;
                connectPort = forward.Tunnel.BindPort;
            }

            var last = opened[^1].Forward.Tunnel;
            return new JumpChainLease(Loopback, last.BindPort, () => CloseChainAsync(opened));
        }
        catch (SshConnectFailedException ex)
        {
            await CloseChainAsync(opened).ConfigureAwait(false);
            throw new InvalidOperationException("Échec du rebond : " + ex.Message, ex);
        }
        catch
        {
            await CloseChainAsync(opened).ConfigureAwait(false);
            throw;
        }
    }

    public Task<ActiveTunnel> StartTunnelAsync(
        SshClient client, TunnelDefinition definition, Guid ownerConnectionId, string ownerName, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.Run(() =>
        {
            try
            {
                ForwardedPort port;
                switch (definition.Kind)
                {
                    case TunnelKind.Local:
                        port = new ForwardedPortLocal(definition.BindAddress, (uint)definition.BindPort, RequireDestination(definition), (uint)DestPort(definition));
                        break;
                    case TunnelKind.Remote:
                        port = new ForwardedPortRemote(definition.BindAddress, (uint)definition.BindPort, RequireDestination(definition), (uint)DestPort(definition));
                        break;
                    default:
                        port = new ForwardedPortDynamic(definition.BindAddress, (uint)definition.BindPort);
                        break;
                }

                return Register(client, port, definition.Kind, definition.BindAddress, definition.BindPort,
                    definition.DestinationHost, definition.DestinationPort, ownerConnectionId, ownerName, false).Tunnel;
            }
            catch (SocketException ex)
            {
                throw new InvalidOperationException($"Impossible d'ouvrir le tunnel sur {definition.BindAddress}:{definition.BindPort} ({ex.SocketErrorCode}).", ex);
            }
            catch (Renci.SshNet.Common.SshException ex)
            {
                throw new InvalidOperationException($"Le serveur a refusé le tunnel {definition.Kind} : {ex.Message}", ex);
            }
        }, ct);
    }

    public Task StopAsync(Guid tunnelId)
    {
        Entry? entry;
        lock (_lock)
        {
            entry = _entries.Find(e => e.Tunnel.Id == tunnelId);
        }

        return entry is null ? Task.CompletedTask : Task.Run(() => Stop(entry));
    }

    public Task StopAllForOwnerAsync(Guid ownerConnectionId)
    {
        List<Entry> owned;
        lock (_lock)
        {
            owned = _entries.Where(e => e.Tunnel.OwnerConnectionId == ownerConnectionId).ToList();
        }

        return owned.Count == 0 ? Task.CompletedTask : Task.Run(() => owned.ForEach(Stop));
    }

    private static (string Host, int Port) NextHop(ConnectionContext context, Guid id)
    {
        var next = context.ResolveSession(id)
            ?? throw new InvalidOperationException("Un hôte de rebond de la chaîne est introuvable (session supprimée ?).");
        return (next.Host, next.Port);
    }

    private Entry StartHop(SshClient client, string destHost, int destPort, Guid owner, string ownerName)
    {
        for (var attempt = 0; ; attempt++)
        {
            var bind = FreePort.Get();
            try
            {
                var port = new ForwardedPortLocal(Loopback, (uint)bind, destHost, (uint)destPort);
                return Register(client, port, TunnelKind.Local, Loopback, bind, destHost, destPort, owner, ownerName, true);
            }
            catch (SocketException) when (attempt < 3)
            {
                // Port repris entre-temps : nouveau tirage.
            }
        }
    }

    private Entry Register(
        SshClient client, ForwardedPort port, TunnelKind kind, string bindAddress, int bindPort,
        string? destHost, int? destPort, Guid owner, string ownerName, bool isHop)
    {
        port.Exception += (_, e) => AppLog.Warn("Erreur sur un tunnel SSH : " + e.Exception.Message);
        client.AddForwardedPort(port);
        try
        {
            port.Start();
        }
        catch
        {
            client.RemoveForwardedPort(port);
            throw;
        }

        var actualPort = port switch
        {
            ForwardedPortLocal l when bindPort == 0 => (int)l.BoundPort,
            ForwardedPortDynamic d when bindPort == 0 => (int)d.BoundPort,
            ForwardedPortRemote r when bindPort == 0 => (int)r.BoundPort,
            _ => bindPort,
        };
        var tunnel = new ActiveTunnel(Guid.NewGuid(), owner, ownerName, kind, bindAddress, actualPort, destHost, destPort, DateTimeOffset.UtcNow, isHop);
        var entry = new Entry(tunnel, client, port);
        lock (_lock)
        {
            _entries.Add(entry);
        }

        TunnelsChanged?.Invoke(this, EventArgs.Empty);
        return entry;
    }

    private void Stop(Entry entry)
    {
        lock (_lock)
        {
            if (!_entries.Remove(entry))
            {
                return;
            }
        }

        try
        {
            entry.Port.Stop();
            if (entry.Client.IsConnected)
            {
                entry.Client.RemoveForwardedPort(entry.Port);
            }

            entry.Port.Dispose();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Arrêt de tunnel : erreur ignorée.", ex);
        }

        TunnelsChanged?.Invoke(this, EventArgs.Empty);
    }

    private async ValueTask CloseChainAsync(List<(Entry Forward, SshHandle Handle)> opened)
    {
        await Task.Run(() =>
        {
            for (var i = opened.Count - 1; i >= 0; i--)
            {
                Stop(opened[i].Forward);
                opened[i].Handle.Dispose();
            }

            opened.Clear();
        }).ConfigureAwait(false);
    }

    private static string RequireDestination(TunnelDefinition d) =>
        string.IsNullOrWhiteSpace(d.DestinationHost)
            ? throw new InvalidOperationException("Hôte de destination manquant pour ce tunnel.")
            : d.DestinationHost;

    private static int DestPort(TunnelDefinition d) =>
        d.DestinationPort is > 0 and <= 65535
            ? d.DestinationPort.Value
            : throw new InvalidOperationException("Port de destination manquant pour ce tunnel.");
}
