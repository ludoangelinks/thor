using System.Diagnostics;
using System.Net.Sockets;

namespace MremoteLP.Protocols;

/// <summary>Mesure la latence par la durée d'établissement d'une connexion TCP (timeout 3 s).</summary>
public sealed class TcpLatencyProbe : ILatencyProbe
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public async Task<TimeSpan?> MeasureAsync(string host, int port, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535)
        {
            return null;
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
}
