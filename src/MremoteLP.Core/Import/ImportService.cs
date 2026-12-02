using MremoteLP.Core.Model;

namespace MremoteLP.Core.Import;

public sealed class ImportService : IImportService
{
    private readonly List<IImporter> _importers;

    public ImportService(IEnumerable<IImporter> importers)
    {
        _importers = [.. importers];
    }

    public IReadOnlyList<IImporter> Importers => _importers;

    public IImporter? DetectImporter(string filePath) => _importers.FirstOrDefault(i => i.CanImport(filePath));

    public ImportReport Commit(ImportPreview preview, FolderNode targetFolder, IReadOnlySet<Guid>? excludedNodeIds = null)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(targetFolder);
        var excluded = excludedNodeIds ?? new HashSet<Guid>();
        var root = preview.Root;
        if (excluded.Contains(root.Id))
        {
            return new ImportReport(0, 0, [], [], root.Id);
        }

        // la racine d'aperçu (« Import mRemoteNG — fichier ») n'est qu'un conteneur : seuls ses enfants sont importés
        var counts = new Counts();
        foreach (var child in root.Children)
        {
            var copy = CopyNode(child, excluded, counts);
            if (copy is not null)
            {
                copy.Parent = targetFolder;
                targetFolder.Children.Add(copy);
            }
        }

        targetFolder.IsExpanded = true;

        var ignored = preview.Items.Where(i => i.Status == ImportItemStatus.Ignored).ToList();
        var warnings = preview.Items
            .Where(i => i.Status == ImportItemStatus.Warning && (i.NodeId is null || counts.Kept.Contains(i.NodeId.Value)))
            .ToList();
        return new ImportReport(counts.Sessions, counts.Folders, ignored, warnings, targetFolder.Id);
    }

    private static TreeNode? CopyNode(TreeNode node, IReadOnlySet<Guid> excluded, Counts counts)
    {
        if (excluded.Contains(node.Id))
        {
            return null;
        }

        if (node is FolderNode folder)
        {
            return Copy(folder, excluded, counts);
        }

        var session = (SessionNode)node;
        counts.Sessions++;
        counts.Kept.Add(session.Id);
        return new SessionNode
        {
            Id = session.Id,
            Name = session.Name,
            Settings = session.Settings.Clone(),
            Protocol = session.Protocol,
            Host = session.Host,
            IsFavorite = session.IsFavorite,
            Notes = session.Notes,
            Icon = session.Icon,
            Tunnels = [.. session.Tunnels],
            LastConnectedUtc = session.LastConnectedUtc,
        };
    }

    private static FolderNode Copy(FolderNode folder, IReadOnlySet<Guid> excluded, Counts counts)
    {
        counts.Folders++;
        counts.Kept.Add(folder.Id);
        var result = new FolderNode
        {
            Id = folder.Id,
            Name = folder.Name,
            Settings = folder.Settings.Clone(),
            IsExpanded = folder.IsExpanded,
            Icon = folder.Icon,
        };
        foreach (var child in folder.Children)
        {
            var copy = CopyNode(child, excluded, counts);
            if (copy is not null)
            {
                copy.Parent = result;
                result.Children.Add(copy);
            }
        }

        return result;
    }

    private sealed class Counts
    {
        public int Sessions { get; set; }

        public int Folders { get; set; }

        public HashSet<Guid> Kept { get; } = [];
    }
}
