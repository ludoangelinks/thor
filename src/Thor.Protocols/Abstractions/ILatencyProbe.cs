namespace Thor.Protocols;

public interface ILatencyProbe
{
    /// <summary>
    /// Latence vers l'hôte : ping ICMP, puis, si <paramref name="allowTcp"/>, durée d'ouverture d'une connexion TCP
    /// sur le port (qui laisse une trace dans les journaux de l'équipement : à éviter pour SSH).
    /// </summary>
    Task<TimeSpan?> MeasureAsync(string host, int port, bool allowTcp, CancellationToken ct = default);
}
