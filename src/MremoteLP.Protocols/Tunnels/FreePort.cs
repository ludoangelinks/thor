using System.Net;
using System.Net.Sockets;

namespace MremoteLP.Protocols;

/// <summary>Obtient un port TCP libre sur la boucle locale (127.0.0.1).</summary>
internal static class FreePort
{
    public static int Get()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        try
        {
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }
}
