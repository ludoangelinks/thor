using MremoteLP.Core.Model;

namespace MremoteLP.Core.Persistence;

public enum SaveResult { Saved, Conflict, Failed }

public record LoadResult(bool Created, bool Migrated, int FromSchemaVersion, string? PreMigrationBackupPath);

public interface ISessionStore
{
    string? FilePath { get; }

    SessionDocument Document { get; }

    bool IsLoaded { get; }

    event EventHandler? DocumentReplaced;

    Task<LoadResult> LoadAsync(string filePath, CancellationToken ct = default);

    Task<SaveResult> SaveAsync(bool force = false, CancellationToken ct = default);

    Task<SaveResult> ReplaceDocumentAsync(SessionDocument newDocument, CancellationToken ct = default);

    Task ReloadAsync(CancellationToken ct = default);

    IReadOnlyList<string> ListBackups();

    Task RestoreBackupAsync(string backupPath, CancellationToken ct = default);
}
