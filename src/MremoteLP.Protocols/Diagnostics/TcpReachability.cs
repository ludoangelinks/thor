using System.Net.Sockets;

namespace MremoteLP.Protocols;

/// <summary>Sonde TCP rapide avant connexion : renvoie un message français explicite en cas d'échec.</summary>
public static class TcpReachability
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    public static async Task<string?> CheckAsync(string host, int port, TimeSpan timeout, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535)
        {
            return $"Adresse ou port invalide : {host}:{port}.";
        }

        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host.Trim(), port, linked.Token).ConfigureAwait(false);
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return $"Hôte injoignable : {host}:{port} ne répond pas (délai de {(int)Math.Ceiling(timeout.TotalSeconds)} s dépassé).";
        }
        catch (SocketException ex)
        {
            return ex.SocketErrorCode switch
            {
                SocketError.HostNotFound or SocketError.NoData =>
                    $"Hôte introuvable : {host} (vérifiez le nom ou l'adresse).",
                SocketError.ConnectionRefused =>
                    $"Connexion refusée par {host}:{port} (service arrêté ou port fermé).",
                _ => $"Hôte injoignable : {host}:{port} ({ex.SocketErrorCode}).",
            };
        }
        catch (IOException ex)
        {
            return $"Hôte injoignable : {host}:{port} ({ex.Message}).";
        }
    }
}
