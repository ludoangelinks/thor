using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Security;

namespace MremoteLP.Core.Persistence;

public sealed class JsonSessionStore(string backupsDirectory, int maxBackups = 10) : ISessionStore
{
    private static readonly UTF8Encoding Utf8 = new(false);
    private readonly BackupManager _backups = new(backupsDirectory, maxBackups);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private SessionDocument _document = SessionDocument.CreateNew();
    private string? _lastHash;

    public string? FilePath { get; private set; }

    public SessionDocument Document => _document;

    public bool IsLoaded { get; private set; }

    public event EventHandler? DocumentReplaced;

    public async Task<LoadResult> LoadAsync(string filePath, CancellationToken ct = default)
    {
        FilePath = Path.GetFullPath(filePath);
        if (!File.Exists(FilePath))
        {
            _document = SessionDocument.CreateNew();
            _lastHash = null;
            await WriteCoreAsync(Utf8.GetBytes(SessionJson.Serialize(_document)), true, false, ct).ConfigureAwait(false);
            IsLoaded = true;
            return new LoadResult(true, false, SessionDocument.CurrentSchemaVersion, null);
        }

        var (document, hash, from) = await ReadFileAsync(FilePath, ct).ConfigureAwait(false);
        string? preBackup = null;
        _lastHash = hash;
        if (from < SessionDocument.CurrentSchemaVersion)
        {
            preBackup = _backups.CreatePreMigrationBackup(FilePath, from);
            await WriteCoreAsync(Utf8.GetBytes(SessionJson.Serialize(document)), true, false, ct).ConfigureAwait(false);
            AppLog.Info($"Fichier de sessions migré de la version {from} à {SessionDocument.CurrentSchemaVersion}.");
        }

        _document = document;
        IsLoaded = true;
        return new LoadResult(false, preBackup is not null, from, preBackup);
    }

    public async Task<SaveResult> SaveAsync(bool force = false, CancellationToken ct = default)
    {
        EnsureLoaded();
        var data = Utf8.GetBytes(SessionJson.Serialize(_document));
        return await TryWriteAsync(data, force, ct).ConfigureAwait(false);
    }

    public async Task<SaveResult> ReplaceDocumentAsync(SessionDocument newDocument, CancellationToken ct = default)
    {
        EnsureLoaded();
        newDocument.RebuildParents();
        var data = Utf8.GetBytes(SessionJson.Serialize(newDocument));
        var result = await TryWriteAsync(data, false, ct).ConfigureAwait(false);
        if (result == SaveResult.Saved)
        {
            _document = newDocument;
            DocumentReplaced?.Invoke(this, EventArgs.Empty);
        }

        return result;
    }

    public async Task ReloadAsync(CancellationToken ct = default)
    {
        EnsureLoaded();
        var (document, hash, _) = await ReadFileAsync(FilePath!, ct).ConfigureAwait(false);
        _document = document;
        _lastHash = hash;
        DocumentReplaced?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<string> ListBackups() => _backups.List();

    public async Task RestoreBackupAsync(string backupPath, CancellationToken ct = default)
    {
        EnsureLoaded();
        var (document, _, _) = await ReadFileAsync(backupPath, ct).ConfigureAwait(false);
        var result = await TryWriteAsync(Utf8.GetBytes(SessionJson.Serialize(document)), true, ct).ConfigureAwait(false);
        if (result != SaveResult.Saved)
        {
            throw new IOException("La restauration de la sauvegarde a échoué.");
        }

        _document = document;
        DocumentReplaced?.Invoke(this, EventArgs.Empty);
    }

    private void EnsureLoaded()
    {
        if (!IsLoaded || FilePath is null)
        {
            throw new InvalidOperationException("Le fichier de sessions n'est pas chargé.");
        }
    }

    private async Task<SaveResult> TryWriteAsync(byte[] data, bool force, CancellationToken ct)
    {
        try
        {
            return await WriteCoreAsync(data, force, true, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Échec de l'écriture du fichier de sessions.", ex);
            return SaveResult.Failed;
        }
    }

    private async Task<SaveResult> WriteCoreAsync(byte[] data, bool force, bool backup, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var path = FilePath!;
            if (File.Exists(path))
            {
                if (!force && _lastHash is not null && AtomicFile.Sha256Hex(await File.ReadAllBytesAsync(path, ct).ConfigureAwait(false)) != _lastHash)
                {
                    return SaveResult.Conflict;
                }

                if (backup)
                {
                    _backups.CreateBackup(path);
                }
            }

            await AtomicFile.WriteAllBytesAsync(path, data, ct).ConfigureAwait(false);
            _lastHash = AtomicFile.Sha256Hex(data);
            return SaveResult.Saved;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task<(SessionDocument Document, string Hash, int FromVersion)> ReadFileAsync(string path, CancellationToken ct)
    {
        var bytes = await File.ReadAllBytesAsync(path, ct).ConfigureAwait(false);
        var hash = AtomicFile.Sha256Hex(bytes);
        var start = bytes is [0xEF, 0xBB, 0xBF, ..] ? 3 : 0;
        try
        {
            var node = JsonNode.Parse(bytes.AsSpan(start)) as JsonObject
                ?? throw new JsonException("Le document racine doit être un objet JSON.");
            var from = SchemaMigrator.Migrate(node);
            return (SessionJson.FromNode(node), hash, from);
        }
        catch (UnsupportedSchemaVersionException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or ArgumentException)
        {
            throw new SessionFileCorruptException(path, ex);
        }
    }
}
