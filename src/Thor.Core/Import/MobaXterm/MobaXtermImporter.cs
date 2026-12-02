using Thor.Core.Model;
using Thor.Core.Security;

namespace Thor.Core.Import.MobaXterm;

public sealed class MobaXtermImporter(MobaXtermTypeTable table) : IImporter
{
    public string DisplayName => "MobaXterm";

    public string FileDialogFilter => "Fichiers MobaXterm (MobaXterm.ini;*.mxtsessions)|*.ini;*.mxtsessions";

    public bool CanImport(string filePath)
    {
        var ext = Path.GetExtension(filePath);
        return (ext.Equals(".ini", StringComparison.OrdinalIgnoreCase) || ext.Equals(".mxtsessions", StringComparison.OrdinalIgnoreCase))
            && MobaXtermIniReader.HasBookmarks(filePath);
    }

    // Aucun mot de passe n'est lu : le protecteur n'est pas utilisé.
    public Task<ImportPreview> PreviewAsync(string filePath, ImportOptions options, ISecretProtector protector, CancellationToken ct = default) =>
        Task.Run(() => Build(filePath, ct), ct);

    private ImportPreview Build(string filePath, CancellationToken ct)
    {
        IReadOnlyList<MobaXtermSection> sections;
        try
        {
            sections = MobaXtermIniReader.Read(filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ImportFormatException("Le fichier MobaXterm est illisible.", ex);
        }

        if (sections.Count == 0)
        {
            throw new ImportFormatException("Aucune section de signets MobaXterm trouvée dans ce fichier.");
        }

        var fileName = Path.GetFileName(filePath);
        var root = new FolderNode { Name = $"Import MobaXterm — {fileName}", IsExpanded = true };
        var folders = new Dictionary<string, FolderNode>(StringComparer.OrdinalIgnoreCase);
        var items = new List<ImportItem>();

        foreach (var section in sections)
        {
            var folder = EnsureFolder(root, folders, items, section.SubRep);
            var folderPath = section.SubRep.Replace('/', '\\').Trim('\\');
            foreach (var bookmark in section.Bookmarks)
            {
                ct.ThrowIfCancellationRequested();
                var path = folderPath.Length == 0 ? bookmark.Name : folderPath + "\\" + bookmark.Name;
                MapBookmark(bookmark, path, folder, items);
            }
        }

        return new ImportPreview
        {
            SourceName = "MobaXterm",
            SourceFile = fileName,
            Root = root,
            Items = items,
            SessionCount = items.Count(i => i.Protocol is not null && i.Status != ImportItemStatus.Ignored),
            FolderCount = items.Count(i => i.SourceType == "Folder"),
            IgnoredCount = items.Count(i => i.Status == ImportItemStatus.Ignored),
        };
    }

    private void MapBookmark(MobaXtermBookmark bookmark, string path, FolderNode folder, List<ImportItem> items)
    {
        if (!MobaXtermIniReader.TryParseValue(bookmark.Value, out var type, out var fields))
        {
            items.Add(new ImportItem(path, bookmark.Name, null, null, null, ImportItemStatus.Ignored, "Signet MobaXterm illisible — ignoré", null));
            return;
        }

        if (!table.Entries.TryGetValue(type, out var entry))
        {
            var unknown = $"type {type}";
            items.Add(new ImportItem(path, bookmark.Name, unknown, null, null, ImportItemStatus.Ignored, $"Session MobaXterm de {unknown} non prise en charge — ignorée", null));
            return;
        }

        var typeText = entry.Label;
        var session = new SessionNode { Name = bookmark.Name, Protocol = entry.Protocol };
        var host = Field(fields, entry.HostIndex) is { } rawHost ? MobaXtermIniReader.Unescape(rawHost) : null;
        if (string.IsNullOrWhiteSpace(host))
        {
            items.Add(new ImportItem(path, bookmark.Name, typeText, entry.Protocol, null, ImportItemStatus.Ignored, "Hôte absent — ignoré", null));
            return;
        }

        if (entry.Protocol == ProtocolKind.Web)
        {
            if (!ApplyWeb(session, host))
            {
                items.Add(new ImportItem(path, bookmark.Name, typeText, entry.Protocol, host, ImportItemStatus.Ignored, "Adresse web invalide — ignorée", null));
                return;
            }
        }
        else
        {
            session.Host = host.Trim();
            if (int.TryParse(Field(fields, entry.PortIndex), out var port) && port is > 0 and <= 65535)
            {
                session.Settings.Port = port;
            }

            var user = Field(fields, entry.UserIndex);
            if (!string.IsNullOrWhiteSpace(user) && user != "<default>")
            {
                MobaXtermProtocolOptions.ApplyUser(session, MobaXtermIniReader.Unescape(user).Trim());
            }

            if (type == MobaXtermTypeTable.SshType && entry.Protocol == ProtocolKind.Ssh)
            {
                MobaXtermProtocolOptions.ApplySsh(fields, session.Settings);
            }
            else if (type == MobaXtermTypeTable.RdpType && entry.Protocol == ProtocolKind.Rdp)
            {
                MobaXtermProtocolOptions.ApplyRdp(fields, session.Settings);
            }
        }

        var warning = entry.Validated
            ? null
            : $"Type {typeText} à valider — vérifiez hôte, port et utilisateur";
        items.Add(new ImportItem(path, bookmark.Name, typeText, entry.Protocol, session.Host,
            warning is null ? ImportItemStatus.Imported : ImportItemStatus.Warning, warning, session.Id));
        folder.Children.Add(session);
        session.Parent = folder;
    }

    private static bool ApplyWeb(SessionNode session, string url)
    {
        var text = url.Contains("://", StringComparison.Ordinal) ? url.Trim() : "https://" + url.Trim();
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        session.Host = uri.DnsSafeHost;
        session.Settings.WebScheme = uri.Scheme;
        if (!uri.IsDefaultPort)
        {
            session.Settings.Port = uri.Port;
        }

        if (uri.PathAndQuery is not ("" or "/"))
        {
            session.Settings.WebPath = uri.PathAndQuery;
        }

        return true;
    }

    private static string? Field(string[] fields, int index) =>
        index >= 0 && index < fields.Length ? fields[index] : null;

    private static FolderNode EnsureFolder(FolderNode root, Dictionary<string, FolderNode> folders, List<ImportItem> items, string subRep)
    {
        var current = root;
        var path = string.Empty;
        var segments = subRep.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var segment in segments)
        {
            path = path.Length == 0 ? segment : path + "\\" + segment;
            if (!folders.TryGetValue(path, out var folder))
            {
                folder = new FolderNode { Name = segment, IsExpanded = true, Parent = current };
                current.Children.Add(folder);
                folders[path] = folder;
                items.Add(new ImportItem(path, segment, "Folder", null, null, ImportItemStatus.Imported, null, folder.Id));
            }

            current = folder;
        }

        return current;
    }
}
