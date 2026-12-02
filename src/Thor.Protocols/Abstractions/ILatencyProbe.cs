namespace Thor.Protocols;

public interface ILatencyProbe
{
    Task<TimeSpan?> MeasureAsync(string host, int port, CancellationToken ct = default);
}
