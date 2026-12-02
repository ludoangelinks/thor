using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using MremoteLP.Core.Model;
using MremoteLP.Core.Security;

namespace MremoteLP.Core.Import.MremoteNg;

public sealed class MremoteNgImporter : IImporter
{
    public string DisplayName => "mRemoteNG";

    public string FileDialogFilter => "Fichiers mRemoteNG (confCons.xml;*.xml)|*.xml";

    public bool CanImport(string filePath)
    {
        try
        {
            if (!filePath.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            using var reader = new StreamReader(filePath);
            var buffer = new char[4096];
            var read = reader.Read(buffer, 0, buffer.Length);
            var head = new string(buffer, 0, read);
            return head.Contains("Connections", StringComparison.Ordinal)
                && (head.Contains("mrng", StringComparison.OrdinalIgnoreCase) || head.Contains("ConfVersion", StringComparison.Ordinal));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public Task<ImportPreview> PreviewAsync(string filePath, ImportOptions options, ISecretProtector protector, CancellationToken ct = default) =>
        Task.Run(() => Build(filePath, options, protector, ct), ct);

    private static ImportPreview Build(string filePath, ImportOptions options, ISecretProtector protector, CancellationToken ct)
    {
        var root = Load(filePath);
        var crypto = MremoteNgCrypto.Create(root, options);
        var container = root;
        if (MremoteNgCrypto.IsFullFileEncryption(root))
        {
            container = DecryptFullFile(root, crypto);
        }

        var fileName = Path.GetFileName(filePath);
        var importRoot = new FolderNode { Name = $"Import mRemoteNG — {fileName}", IsExpanded = true };
        var mapper = new MremoteNgNodeMapper(crypto, protector);
        mapper.MapChildren(container, importRoot, string.Empty, ct);
        var items = mapper.Items;
        return new ImportPreview
        {
            SourceName = "mRemoteNG",
            SourceFile = fileName,
            Root = importRoot,
            Items = items,
            SessionCount = items.Count(i => i.Protocol is not null && i.Status != ImportItemStatus.Ignored),
            FolderCount = items.Count(i => i.SourceType == "Container"),
            IgnoredCount = items.Count(i => i.Status == ImportItemStatus.Ignored),
        };
    }

    private static XElement Load(string filePath)
    {
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(filePath, settings);
            var doc = XDocument.Load(reader);
            var root = doc.Root;
            if (root is null || root.Name.LocalName != "Connections")
            {
                throw new ImportFormatException("Ce fichier n'est pas un fichier de connexions mRemoteNG (confCons.xml).");
            }

            return root;
        }
        catch (XmlException ex)
        {
            throw new ImportFormatException("Le fichier XML est illisible ou invalide.", ex);
        }
    }

    private static XElement DecryptFullFile(XElement root, MremoteNgCrypto crypto)
    {
        try
        {
            var xml = crypto.DecryptToString(root.Value);
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader("<Nodes>" + xml + "</Nodes>"), settings);
            return XElement.Load(reader);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or XmlException)
        {
            throw new ImportFormatException("Le contenu chiffré du fichier mRemoteNG est illisible.", ex);
        }
    }
}
