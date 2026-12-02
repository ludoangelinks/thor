using MremoteLP.Core.Logging;

namespace MremoteLP.Protocols;

/// <summary>File de transferts SFTP en arrière-plan, avec concurrence limitée et annulation.</summary>
public sealed class TransferQueue(int maxConcurrent = 2) : ITransferQueue
{
    private sealed class InlineProgress(Action<long> action) : IProgress<long>
    {
        public void Report(long value) => action(value);
    }

    private readonly SemaphoreSlim _slots = new(Math.Max(1, maxConcurrent));
    private readonly object _lock = new();
    private readonly List<TransferItem> _items = [];

    public event EventHandler? ItemsChanged;

    public IReadOnlyList<TransferItem> Items
    {
        get
        {
            lock (_lock)
            {
                return _items.ToList();
            }
        }
    }

    public TransferItem EnqueueUpload(ISftpSession session, string localPath, string remoteDirectory)
    {
        var isDirectory = Directory.Exists(localPath);
        var name = Path.GetFileName(localPath.TrimEnd('\\', '/'));
        var remote = Join(remoteDirectory, name);
        var item = new TransferItem(TransferDirection.Upload, localPath, remote, isDirectory ? 0 : new FileInfo(localPath).Length);
        Add(item, async ct =>
        {
            if (isDirectory)
            {
                item.TotalBytes = SumLocal(localPath);
                await UploadDirectoryAsync(session, item, localPath, remote, 0, ct).ConfigureAwait(false);
            }
            else
            {
                await session.UploadFileAsync(localPath, remote, new InlineProgress(item.ReportProgress), ct).ConfigureAwait(false);
            }
        });
        return item;
    }

    public TransferItem EnqueueDownload(ISftpSession session, RemoteEntry entry, string localDirectory)
    {
        var local = Path.Combine(localDirectory, entry.Name);
        var item = new TransferItem(TransferDirection.Download, entry.FullPath, local, entry.IsDirectory ? 0 : entry.Size);
        Add(item, async ct =>
        {
            if (entry.IsDirectory)
            {
                item.TotalBytes = await SumRemoteAsync(session, entry.FullPath, ct).ConfigureAwait(false);
                await DownloadDirectoryAsync(session, item, entry.FullPath, local, 0, ct).ConfigureAwait(false);
            }
            else
            {
                Directory.CreateDirectory(localDirectory);
                await session.DownloadFileAsync(entry.FullPath, local, new InlineProgress(item.ReportProgress), ct).ConfigureAwait(false);
            }
        });
        return item;
    }

    public void Cancel(Guid transferId)
    {
        TransferItem? item;
        lock (_lock)
        {
            item = _items.Find(i => i.Id == transferId);
        }

        if (item is not null && item.Status is TransferStatus.Queued or TransferStatus.Running)
        {
            item.Cancellation.Cancel();
        }
    }

    public void ClearFinished()
    {
        lock (_lock)
        {
            _items.RemoveAll(i => i.Status is TransferStatus.Completed or TransferStatus.Failed or TransferStatus.Cancelled);
        }

        ItemsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Add(TransferItem item, Func<CancellationToken, Task> work)
    {
        lock (_lock)
        {
            _items.Add(item);
        }

        ItemsChanged?.Invoke(this, EventArgs.Empty);
        _ = Task.Run(() => RunAsync(item, work));
    }

    private async Task RunAsync(TransferItem item, Func<CancellationToken, Task> work)
    {
        var ct = item.Cancellation.Token;
        try
        {
            await _slots.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Finish(item, TransferStatus.Cancelled, null);
            return;
        }

        try
        {
            item.SetStatus(TransferStatus.Running);
            ItemsChanged?.Invoke(this, EventArgs.Empty);
            await work(ct).ConfigureAwait(false);
            Finish(item, TransferStatus.Completed, null);
        }
        catch (OperationCanceledException)
        {
            Finish(item, TransferStatus.Cancelled, null);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Transfert SFTP échoué : {item.DisplayName}", ex);
            Finish(item, TransferStatus.Failed, "Échec du transfert : " + ex.Message);
        }
        finally
        {
            _slots.Release();
        }
    }

    private void Finish(TransferItem item, TransferStatus status, string? error)
    {
        item.SetStatus(status, error);
        ItemsChanged?.Invoke(this, EventArgs.Empty);
    }

    private static async Task UploadDirectoryAsync(
        ISftpSession session, TransferItem item, string local, string remote, long done, CancellationToken ct)
    {
        if (!await session.ExistsAsync(remote, ct).ConfigureAwait(false))
        {
            await session.CreateDirectoryAsync(remote, ct).ConfigureAwait(false);
        }

        foreach (var dir in Directory.EnumerateDirectories(local))
        {
            ct.ThrowIfCancellationRequested();
            await UploadDirectoryAsync(session, item, dir, Join(remote, Path.GetFileName(dir)), item.TransferredBytes, ct).ConfigureAwait(false);
        }

        foreach (var file in Directory.EnumerateFiles(local))
        {
            ct.ThrowIfCancellationRequested();
            var baseline = item.TransferredBytes;
            await session.UploadFileAsync(file, Join(remote, Path.GetFileName(file)),
                new InlineProgress(n => item.ReportProgress(baseline + n)), ct).ConfigureAwait(false);
            item.ReportProgress(baseline + new FileInfo(file).Length);
        }
    }

    private static async Task DownloadDirectoryAsync(
        ISftpSession session, TransferItem item, string remote, string local, long done, CancellationToken ct)
    {
        Directory.CreateDirectory(local);
        foreach (var entry in await session.ListAsync(remote, ct).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            var target = Path.Combine(local, entry.Name);
            if (entry.IsDirectory)
            {
                await DownloadDirectoryAsync(session, item, entry.FullPath, target, item.TransferredBytes, ct).ConfigureAwait(false);
                continue;
            }

            var baseline = item.TransferredBytes;
            await session.DownloadFileAsync(entry.FullPath, target,
                new InlineProgress(n => item.ReportProgress(baseline + n)), ct).ConfigureAwait(false);
            item.ReportProgress(baseline + entry.Size);
        }
    }

    private static long SumLocal(string path) =>
        new DirectoryInfo(path).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);

    private static async Task<long> SumRemoteAsync(ISftpSession session, string path, CancellationToken ct)
    {
        long total = 0;
        foreach (var entry in await session.ListAsync(path, ct).ConfigureAwait(false))
        {
            total += entry.IsDirectory ? await SumRemoteAsync(session, entry.FullPath, ct).ConfigureAwait(false) : entry.Size;
        }

        return total;
    }

    private static string Join(string directory, string name) =>
        directory.EndsWith('/') ? directory + name : directory + "/" + name;
}
