using System.ComponentModel;
using System.Diagnostics;

namespace MremoteLP.Protocols;

public record RemoteEntry(
    string Name,
    string FullPath,
    bool IsDirectory,
    bool IsSymlink,
    long Size,
    DateTime LastWriteTimeUtc,
    string Permissions,
    int Mode);

public interface ISftpSession : IAsyncDisposable
{
    string HomeDirectory { get; }

    bool IsConnected { get; }

    string DisplayName { get; }

    Task<IReadOnlyList<RemoteEntry>> ListAsync(string path, CancellationToken ct = default);

    Task<bool> ExistsAsync(string path, CancellationToken ct = default);

    Task CreateDirectoryAsync(string path, CancellationToken ct = default);

    Task RenameAsync(string fromPath, string toPath, CancellationToken ct = default);

    Task DeleteAsync(string path, bool recursive, CancellationToken ct = default);

    Task ChmodAsync(string path, int mode, CancellationToken ct = default);

    Task UploadFileAsync(string localPath, string remotePath, IProgress<long>? progress, CancellationToken ct);

    Task DownloadFileAsync(string remotePath, string localPath, IProgress<long>? progress, CancellationToken ct);
}

public enum TransferDirection { Upload, Download }

public enum TransferStatus { Queued, Running, Completed, Failed, Cancelled }

public sealed class TransferItem(TransferDirection direction, string source, string destination, long totalBytes) : INotifyPropertyChanged
{
    private const long NotifyIntervalMs = 100;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _lastNotifyMs = -NotifyIntervalMs;
    private long _lastSampleMs;
    private long _lastSampleBytes;
    private long _transferred;
    private double _bytesPerSecond;
    private TransferStatus _status = TransferStatus.Queued;
    private string? _error;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; } = Guid.NewGuid();

    public TransferDirection Direction { get; } = direction;

    public string Source { get; } = source;

    public string Destination { get; } = destination;

    public string DisplayName { get; } = source.Replace('\\', '/').TrimEnd('/').Split('/')[^1];

    public long TotalBytes { get; set; } = totalBytes;

    public long TransferredBytes => Interlocked.Read(ref _transferred);

    public double Percent => TotalBytes <= 0 ? (Status == TransferStatus.Completed ? 100 : 0) : Math.Min(100, TransferredBytes * 100.0 / TotalBytes);

    public double BytesPerSecond => _bytesPerSecond;

    public TransferStatus Status => _status;

    public string? Error => _error;

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public CancellationTokenSource Cancellation { get; } = new();

    public void ReportProgress(long transferred)
    {
        Interlocked.Exchange(ref _transferred, transferred);
        var now = _clock.ElapsedMilliseconds;
        if (now - Interlocked.Read(ref _lastNotifyMs) < NotifyIntervalMs)
        {
            return;
        }

        Interlocked.Exchange(ref _lastNotifyMs, now);
        var elapsed = now - _lastSampleMs;
        if (elapsed > 0)
        {
            _bytesPerSecond = (transferred - _lastSampleBytes) * 1000.0 / elapsed;
            _lastSampleMs = now;
            _lastSampleBytes = transferred;
        }

        Raise(nameof(TransferredBytes));
        Raise(nameof(Percent));
        Raise(nameof(BytesPerSecond));
    }

    public void SetStatus(TransferStatus status, string? error = null)
    {
        _status = status;
        _error = error;
        if (status == TransferStatus.Running)
        {
            StartedAt ??= DateTimeOffset.UtcNow;
        }
        else if (status is TransferStatus.Completed or TransferStatus.Failed or TransferStatus.Cancelled)
        {
            CompletedAt = DateTimeOffset.UtcNow;
            _bytesPerSecond = 0;
            if (status == TransferStatus.Completed && TotalBytes > 0)
            {
                Interlocked.Exchange(ref _transferred, TotalBytes);
            }
        }

        Raise(nameof(Status));
        Raise(nameof(Error));
        Raise(nameof(TransferredBytes));
        Raise(nameof(Percent));
        Raise(nameof(BytesPerSecond));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public interface ITransferQueue
{
    IReadOnlyList<TransferItem> Items { get; }

    event EventHandler? ItemsChanged;

    TransferItem EnqueueUpload(ISftpSession session, string localPath, string remoteDirectory);

    TransferItem EnqueueDownload(ISftpSession session, RemoteEntry entry, string localDirectory);

    void Cancel(Guid transferId);

    void ClearFinished();
}
