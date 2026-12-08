using Thor.Core.Logging;
using Renci.SshNet;
using Renci.SshNet.Sftp;

namespace Thor.Protocols;

/// <summary>Session SFTP au-dessus d'un SftpClient déjà connecté (même ConnectionInfo que le shell SSH).</summary>
internal sealed class SftpSession(SftpClient client, string displayName, Action? onDisposed = null) : ISftpSession
{
    private int _disposed;

    public string HomeDirectory { get; } = client.WorkingDirectory;

    public bool IsConnected => _disposed == 0 && client.IsConnected;

    public string DisplayName { get; } = displayName;

    public async Task<IReadOnlyList<RemoteEntry>> ListAsync(string path, CancellationToken ct = default)
    {
        var result = new List<RemoteEntry>();
        await foreach (var file in client.ListDirectoryAsync(path, ct).ConfigureAwait(false))
        {
            if (file.Name is "." or "..")
            {
                continue;
            }

            result.Add(ToEntry(file));
        }

        return result.OrderByDescending(e => e.IsDirectory).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public Task<bool> ExistsAsync(string path, CancellationToken ct = default) => client.ExistsAsync(path, ct);

    public Task CreateDirectoryAsync(string path, CancellationToken ct = default) => client.CreateDirectoryAsync(path, ct);

    public Task RenameAsync(string fromPath, string toPath, CancellationToken ct = default) =>
        client.RenameFileAsync(fromPath, toPath, ct);

    public async Task DeleteAsync(string path, bool recursive, CancellationToken ct = default)
    {
        var attributes = await client.GetAttributesAsync(path, ct).ConfigureAwait(false);
        if (!attributes.IsDirectory)
        {
            await client.DeleteFileAsync(path, ct).ConfigureAwait(false);
            return;
        }

        if (recursive)
        {
            foreach (var child in await ListAsync(path, ct).ConfigureAwait(false))
            {
                await DeleteAsync(child.FullPath, true, ct).ConfigureAwait(false);
            }
        }

        await client.DeleteDirectoryAsync(path, ct).ConfigureAwait(false);
    }

    public Task ChmodAsync(string path, int mode, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.Run(() => client.SetAttributes(path, WithMode(client.GetAttributes(path), mode)), ct);
    }

    // ChangePermissions de SSH.NET lit les chiffres octaux écrits en décimal (640) et refuse les bits spéciaux :
    // on règle donc chaque droit à partir des bits Unix fournis par l'interface
    private static Renci.SshNet.Sftp.SftpFileAttributes WithMode(Renci.SshNet.Sftp.SftpFileAttributes a, int mode)
    {
        a.IsUIDBitSet = (mode & 0x800) != 0;
        a.IsGroupIDBitSet = (mode & 0x400) != 0;
        a.IsStickyBitSet = (mode & 0x200) != 0;
        a.OwnerCanRead = (mode & 0x100) != 0;
        a.OwnerCanWrite = (mode & 0x80) != 0;
        a.OwnerCanExecute = (mode & 0x40) != 0;
        a.GroupCanRead = (mode & 0x20) != 0;
        a.GroupCanWrite = (mode & 0x10) != 0;
        a.GroupCanExecute = (mode & 0x8) != 0;
        a.OthersCanRead = (mode & 0x4) != 0;
        a.OthersCanWrite = (mode & 0x2) != 0;
        a.OthersCanExecute = (mode & 0x1) != 0;
        return a;
    }

    public async Task UploadFileAsync(string localPath, string remotePath, IProgress<long>? progress, CancellationToken ct)
    {
        try
        {
            await using var source = new ProgressStream(
                new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true),
                total => progress?.Report(total));
            await client.UploadFileAsync(source, remotePath, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException || ct.IsCancellationRequested)
        {
            await TryDeleteRemoteAsync(remotePath).ConfigureAwait(false);
            throw new OperationCanceledException("Transfert annulé.", ex, ct);
        }
    }

    public async Task DownloadFileAsync(string remotePath, string localPath, IProgress<long>? progress, CancellationToken ct)
    {
        try
        {
            await using var target = new ProgressStream(
                new FileStream(localPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true),
                total => progress?.Report(total));
            await client.DownloadFileAsync(remotePath, target, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            TryDeleteLocal(localPath);
            if (ex is OperationCanceledException || ct.IsCancellationRequested)
            {
                throw new OperationCanceledException("Transfert annulé.", ex, ct);
            }

            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            try
            {
                if (client.IsConnected)
                {
                    client.Disconnect();
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn("Fermeture SFTP : erreur ignorée.", ex);
            }

            client.Dispose();
            onDisposed?.Invoke();
        }

        return ValueTask.CompletedTask;
    }

    private static RemoteEntry ToEntry(ISftpFile f)
    {
        var mode = PermissionsFormatter.FromFlags(
            f.OwnerCanRead, f.OwnerCanWrite, f.OwnerCanExecute,
            f.GroupCanRead, f.GroupCanWrite, f.GroupCanExecute,
            f.OthersCanRead, f.OthersCanWrite, f.OthersCanExecute)
            | (f.Attributes.IsUIDBitSet ? 0x800 : 0)
            | (f.Attributes.IsGroupIDBitSet ? 0x400 : 0)
            | (f.Attributes.IsStickyBitSet ? 0x200 : 0);
        return new RemoteEntry(f.Name, f.FullName, f.IsDirectory, f.IsSymbolicLink, f.Length, f.LastWriteTimeUtc,
            PermissionsFormatter.Format(mode), mode);
    }

    private async Task TryDeleteRemoteAsync(string remotePath)
    {
        try
        {
            if (client.IsConnected)
            {
                await client.DeleteFileAsync(remotePath, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Suppression du fichier distant partiel impossible.", ex);
        }
    }

    private static void TryDeleteLocal(string localPath)
    {
        try
        {
            File.Delete(localPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("Suppression du fichier local partiel impossible.", ex);
        }
    }
}
