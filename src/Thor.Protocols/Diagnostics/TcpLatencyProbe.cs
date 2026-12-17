using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Thor.Protocols;

/// <summary>Mesure la latence par ping ICMP, sinon (si autorisé) par l'établissement d'une connexion TCP (timeout 3 s).</summary>
public sealed class TcpLatencyProbe : ILatencyProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public async Task<TimeSpan?> MeasureAsync(string host, int port, bool allowTcp, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535)
        {
            return null;
        }

        var icmp = await PingAsync(host.Trim(), ct).ConfigureAwait(false);
        if (icmp is not null || !allowTcp)
        {
            return icmp;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        using var client = new TcpClient();
        var clock = Stopwatch.StartNew();
        try
        {
            await client.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
            clock.Stop();
            return clock.Elapsed;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException)
        {
            return null;
        }
    }

    // ping bloqué par un pare-feu ou nom introuvable : null, sans lever
    private static async Task<TimeSpan?> PingAsync(string host, CancellationToken ct)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, Timeout, null, null, ct).ConfigureAwait(false);
            return reply.Status == IPStatus.Success ? TimeSpan.FromMilliseconds(Math.Max(1, reply.RoundtripTime)) : null;
        }
        catch (Exception ex) when (ex is PingException or SocketException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }
}
