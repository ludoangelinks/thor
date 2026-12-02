using MremoteLP.Core.Model;
using MremoteLP.Core.Security;

namespace MremoteLP.Core.Import;

public record ImportOptions(string? FilePassword = null);

public enum ImportItemStatus { Imported, Ignored, Warning }

public record ImportItem(
    string Path,
    string Name,
    string? SourceType,
    ProtocolKind? Protocol,
    string? Host,
    ImportItemStatus Status,
    string? Reason,
    Guid? NodeId);

public sealed class ImportPreview
{
    public required string SourceName { get; init; }
    public required string SourceFile { get; init; }
    public required FolderNode Root { get; init; }
    public required IReadOnlyList<ImportItem> Items { get; init; }
    public int SessionCount { get; init; }
    public int FolderCount { get; init; }
    public int IgnoredCount { get; init; }
}

public record ImportReport(
    int ImportedSessions,
    int ImportedFolders,
    IReadOnlyList<ImportItem> Ignored,
    IReadOnlyList<ImportItem> Warnings,
    Guid ImportedRootId); // dossier cible ayant reçu les nœuds importés

public class ImportPasswordRequiredException : Exception
{
    public ImportPasswordRequiredException(bool wasWrongPassword)
        : base(wasWrongPassword
            ? "Mot de passe du fichier incorrect."
            : "Ce fichier est protégé par un mot de passe.")
    {
        WasWrongPassword = wasWrongPassword;
    }

    public bool WasWrongPassword { get; }
}

public class ImportFormatException : Exception
{
    public ImportFormatException(string message)
        : base(message)
    {
    }

    public ImportFormatException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

public interface IImporter
{
    string DisplayName { get; }

    string FileDialogFilter { get; }

    bool CanImport(string filePath);

    Task<ImportPreview> PreviewAsync(string filePath, ImportOptions options, ISecretProtector protector, CancellationToken ct = default);
}

public interface IImportService
{
    IReadOnlyList<IImporter> Importers { get; }

    IImporter? DetectImporter(string filePath);

    ImportReport Commit(ImportPreview preview, FolderNode targetFolder, IReadOnlySet<Guid>? excludedNodeIds = null);
}
