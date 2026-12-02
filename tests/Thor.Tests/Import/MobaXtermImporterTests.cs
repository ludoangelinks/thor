using Thor.Core.Import;
using Thor.Core.Import.MobaXterm;
using Thor.Core.Model;

namespace Thor.Tests.Import;

public class MobaXtermImporterTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "thor-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeSecretProtector _protector = new();

    public MobaXtermImporterTests()
    {
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    private static string DataFile(string name) => Path.Combine(AppContext.BaseDirectory, "TestData", name);

    private static IEnumerable<TreeNode> Flatten(FolderNode folder)
    {
        foreach (var child in folder.Children)
        {
            yield return child;
            if (child is FolderNode sub)
            {
                foreach (var nested in Flatten(sub))
                {
                    yield return nested;
                }
            }
        }
    }

    private static SessionNode Session(ImportPreview p, string name) =>
        Flatten(p.Root).OfType<SessionNode>().Single(s => s.Name == name);

    private static MobaXtermImporter Importer() => new(MobaXtermTypeTable.Default);

    [Fact]
    public async Task Ini_ImportsSshRdpBrowser_WithSubRepFolders()
    {
        var importer = Importer();
        Assert.True(importer.CanImport(DataFile("MobaXterm.ini")));

        var preview = await importer.PreviewAsync(DataFile("MobaXterm.ini"), new ImportOptions(), _protector);

        var ssh = Session(preview, "srv-ssh");
        Assert.Equal(ProtocolKind.Ssh, ssh.Protocol);
        Assert.Equal("10.1.1.10", ssh.Host);
        Assert.Equal(22, ssh.Settings.Port);
        Assert.Equal("admin", ssh.Settings.Username);
        var rdp = Session(preview, "rdp-poste");
        Assert.Equal(ProtocolKind.Rdp, rdp.Protocol);
        Assert.Equal("10.1.1.20", rdp.Host);
        Assert.Equal("bob", rdp.Settings.Username);
        Assert.Equal("CORP", rdp.Settings.Domain);
        Assert.True(rdp.Settings.RdpAdminSession);
        Assert.True(rdp.Settings.RdpRedirectDrives);
        Assert.True(rdp.Settings.RdpRedirectClipboard);
        Assert.True(rdp.Settings.RdpUseNla);
        Assert.Equal(RdpResolutionMode.FullScreen, rdp.Settings.RdpResolutionMode);
        Assert.Equal(RdpAudioMode.Remote, rdp.Settings.RdpAudioMode);
        Assert.Equal(32, rdp.Settings.RdpColorDepth);
        var web = Session(preview, "portail");
        Assert.Equal(ProtocolKind.Web, web.Protocol);
        Assert.Equal("portail.corp.local", web.Host);
        Assert.Equal("https", web.Settings.WebScheme);
        Assert.Equal(8443, web.Settings.Port);
        Assert.Equal("/app", web.Settings.WebPath);

        var prod = Assert.IsType<FolderNode>(preview.Root.Children.OfType<FolderNode>().Single(f => f.Name == "Production"));
        var webFolder = Assert.IsType<FolderNode>(Assert.Single(prod.Children));
        Assert.Equal("Web", webFolder.Name);
        Assert.Equal("web-01", Assert.Single(webFolder.Children).Name);
        Assert.Equal(2, preview.FolderCount);
    }

    [Fact]
    public async Task Mxtsessions_Imports()
    {
        var importer = Importer();
        Assert.True(importer.CanImport(DataFile("sample.mxtsessions")));

        var preview = await importer.PreviewAsync(DataFile("sample.mxtsessions"), new ImportOptions(), _protector);

        var folder = Assert.IsType<FolderNode>(Assert.Single(preview.Root.Children));
        Assert.Equal("Export", folder.Name);
        Assert.Equal(["bastion", "poste-rdp"], folder.Children.Select(c => c.Name).ToArray());
    }

    [Fact]
    public async Task UnknownTypeCode_ReportedIgnored()
    {
        var preview = await Importer().PreviewAsync(DataFile("MobaXterm.ini"), new ImportOptions(), _protector);

        var ignored = Assert.Single(preview.Items, i => i.Status == ImportItemStatus.Ignored);
        Assert.Equal("mystere", ignored.Name);
        Assert.Equal("Session MobaXterm de type 99 non prise en charge — ignorée", ignored.Reason);
        Assert.Equal(1, preview.IgnoredCount);
    }

    [Fact]
    public async Task TypeTableOverride_AddsCode()
    {
        var overridePath = Path.Combine(_dir, "types.json");
        File.WriteAllText(overridePath, """[{"type":99,"protocol":"ssh","hostIndex":1,"portIndex":2,"userIndex":3,"label":"SSH perso","validated":true}]""");
        var table = MobaXtermTypeTable.LoadOrDefault(overridePath);

        var preview = await new MobaXtermImporter(table).PreviewAsync(DataFile("MobaXterm.ini"), new ImportOptions(), _protector);

        Assert.Equal(0, preview.IgnoredCount);
        Assert.Equal("10.1.1.99", Session(preview, "mystere").Host);
        Assert.Equal(4, table.Entries.Count);
        Assert.DoesNotContain(preview.Items, i => i.Name == "mystere" && i.Status == ImportItemStatus.Warning);
    }

    [Fact]
    public void LoadOrDefault_MissingFile_ReturnsDefault()
    {
        var table = MobaXtermTypeTable.LoadOrDefault(Path.Combine(_dir, "absent.json"));

        Assert.Same(MobaXtermTypeTable.Default, table);
        Assert.All(table.Entries.Values, e => Assert.True(e.Validated));
        Assert.Equal([0, 4, 11], table.Entries.Keys.Order().ToArray());
    }

    [Fact]
    public async Task NoPasswordImported()
    {
        var preview = await Importer().PreviewAsync(DataFile("MobaXterm.ini"), new ImportOptions(), _protector);

        Assert.All(Flatten(preview.Root), n => Assert.Null(n.Settings.PasswordEnc));
    }

    [Fact]
    public async Task DefaultTypes_ImportWithoutWarning()
    {
        var preview = await Importer().PreviewAsync(DataFile("MobaXterm.ini"), new ImportOptions(), _protector);

        Assert.DoesNotContain(preview.Items, i => i.Status == ImportItemStatus.Warning);
        Assert.Equal("SSH", preview.Items.Single(i => i.Name == "srv-ssh").SourceType);
    }

    [Fact]
    public async Task CustomIconAndLogoutMarker_UseSessionType()
    {
        var preview = await Importer().PreviewAsync(DataFile("MobaXterm.ini"), new ImportOptions(), _protector);

        var ssh = Session(preview, "cle-perso");
        Assert.Equal(ProtocolKind.Ssh, ssh.Protocol);
        Assert.Equal("bastion#2.corp.local", ssh.Host);
        Assert.Equal(2200, ssh.Settings.Port);
        Assert.Equal("ops", ssh.Settings.Username);
        Assert.Equal(@"C:\Keys\ops.ppk", ssh.Settings.PrivateKeyPath);
        Assert.Equal(SshAuthMethod.PrivateKey, ssh.Settings.SshAuthMethod);
    }

    [Fact]
    public async Task Windows1252File_DecodesAccents()
    {
        var file = Path.Combine(_dir, "accents.mxtsessions");
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        File.WriteAllText(file, "[Bookmarks]\r\nSubRep=Sièges\r\nImgNum=42\r\nserveur-étage=#109#0%10.0.0.5%22%%#0# #-1\r\n", System.Text.Encoding.GetEncoding(1252));

        var preview = await Importer().PreviewAsync(file, new ImportOptions(), _protector);

        var folder = Assert.IsType<FolderNode>(Assert.Single(preview.Root.Children));
        Assert.Equal("Sièges", folder.Name);
        Assert.Equal("serveur-étage", Assert.Single(folder.Children).Name);
    }
}
