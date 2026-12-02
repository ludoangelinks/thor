using MremoteLP.Core.Import;
using MremoteLP.Core.Import.MremoteNg;
using MremoteLP.Core.Model;
using MremoteLP.Tests.Support;

namespace MremoteLP.Tests.Import;

public class MremoteNgImporterTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mremotelp-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeSecretProtector _protector = new();
    private readonly MremoteNgImporter _importer = new();

    public MremoteNgImporterTests()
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

    private static string Template(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", name));

    private string WriteGcm(string password = "mR3m", Func<string, string>? tweak = null)
    {
        var template = Template("confCons.template.xml");
        if (tweak is not null)
        {
            template = tweak(template);
        }

        var path = Path.Combine(_dir, "confCons.xml");
        File.WriteAllText(path, MremoteNgTestEncryptor.ExpandGcm(template, password));
        return path;
    }

    private static SessionNode Session(ImportPreview preview, string name) =>
        Flatten(preview.Root).OfType<SessionNode>().Single(s => s.Name == name);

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

    [Fact]
    public async Task Gcm_DefaultPassword_ImportsTreeProtocolsPasswords()
    {
        var path = WriteGcm();
        Assert.True(_importer.CanImport(path));

        var preview = await _importer.PreviewAsync(path, new ImportOptions(), _protector);

        Assert.StartsWith("Import mRemoteNG — confCons.xml", preview.Root.Name);
        var clients = Assert.IsType<FolderNode>(preview.Root.Children.First());
        Assert.Equal("Clients", clients.Name);
        Assert.Equal("corp-user", clients.Settings.Username);
        Assert.Equal("FolderPw1", _protector.Reveal(clients.Settings.PasswordEnc));

        var web = Session(preview, "srv-web");
        Assert.Equal(ProtocolKind.Ssh, web.Protocol);
        Assert.Equal("10.0.0.5", web.Host);
        Assert.Equal(2222, web.Settings.Port);
        Assert.Equal("admin", web.Settings.Username);
        Assert.True(web.IsFavorite);
        Assert.Equal("Serveur web principal", web.Notes);
        Assert.StartsWith("enc:v1:", web.Settings.PasswordEnc);
        Assert.Equal("S3cret!é", _protector.Reveal(web.Settings.PasswordEnc));

        var ad = Session(preview, "srv-ad");
        Assert.Equal(ProtocolKind.Rdp, ad.Protocol);
        Assert.Equal("CORP", ad.Settings.Domain);
        Assert.Equal(RdpResolutionMode.Fixed, ad.Settings.RdpResolutionMode);
        Assert.Equal(1280, ad.Settings.RdpWidth);
        Assert.Equal(720, ad.Settings.RdpHeight);
        Assert.Equal(16, ad.Settings.RdpColorDepth);
        Assert.True(ad.Settings.RdpUseNla);
        Assert.True(ad.Settings.RdpRedirectDrives);
        Assert.False(ad.Settings.RdpRedirectClipboard);
        Assert.Equal(RdpAudioMode.None, ad.Settings.RdpAudioMode);
        Assert.True(ad.Settings.RdpAdminSession);

        var esxi = Session(preview, "esxi01");
        Assert.Equal(ProtocolKind.Web, esxi.Protocol);
        Assert.Equal("https", esxi.Settings.WebScheme);
        Assert.Null(esxi.Settings.PasswordEnc);

        Assert.Equal("http", Session(preview, "web-http").Settings.WebScheme);
        Assert.Equal(2, preview.FolderCount);
        Assert.Equal(5, preview.SessionCount);
        Assert.Equal(1, preview.IgnoredCount);
    }

    private async Task<ImportPreview> PreviewFolders()
    {
        var path = Path.Combine(_dir, "folders.xml");
        File.WriteAllText(path, MremoteNgTestEncryptor.ExpandGcm(Template("confCons-folders.template.xml"), "mR3m"));
        return await _importer.PreviewAsync(path, new ImportOptions(), _protector);
    }

    private static FolderNode Folder(ImportPreview preview, string name) =>
        Assert.IsType<FolderNode>(Flatten(preview.Root).Single(n => n.Name == name));

    [Fact]
    public async Task Folder_RdpAndPortSettings_Imported()
    {
        var s = Folder(await PreviewFolders(), "Serveurs").Settings;

        Assert.Equal(3390, s.Port);
        Assert.Equal(RdpResolutionMode.Fixed, s.RdpResolutionMode);
        Assert.Equal(1920, s.RdpWidth);
        Assert.Equal(1080, s.RdpHeight);
        Assert.Equal(32, s.RdpColorDepth);
        Assert.True(s.RdpUseNla);
        Assert.True(s.RdpRedirectDrives);
        Assert.False(s.RdpRedirectClipboard);
        Assert.Equal(RdpAudioMode.Remote, s.RdpAudioMode);
        Assert.True(s.RdpAdminSession);
    }

    [Fact]
    public async Task Folder_InheritFlags_LeaveNull()
    {
        var s = Folder(await PreviewFolders(), "Sous-herite").Settings;

        Assert.Null(s.Port);
        Assert.Null(s.RdpResolutionMode);
        Assert.Null(s.RdpWidth);
        Assert.Null(s.RdpHeight);
        Assert.Null(s.RdpColorDepth);
        Assert.Null(s.RdpUseNla);
        Assert.Null(s.RdpRedirectDrives);
        Assert.Null(s.RdpRedirectClipboard);
        Assert.Null(s.RdpAudioMode);
        Assert.Null(s.RdpAdminSession);
    }

    [Fact]
    public async Task ChildInheritingFromFolder_ResolvesFolderValues()
    {
        var preview = await PreviewFolders();
        var child = Session(preview, "enfant-herite");
        Assert.Null(child.Settings.Port);
        Assert.Null(child.Settings.RdpColorDepth);
        Assert.Null(child.Settings.RdpUseNla);

        using var fx = await StoreFixture.CreateAsync();
        var resolved = new MremoteLP.Core.Inheritance.InheritanceResolver(fx.Store).Resolve(child);

        Assert.Equal(3390, resolved.Port);
        Assert.Equal(32, resolved.RdpColorDepth);
        Assert.True(resolved.RdpUseNla);
        Assert.Equal(1920, resolved.RdpWidth);
        Assert.True(resolved.RdpRedirectDrives);
        Assert.False(resolved.RdpRedirectClipboard);
        Assert.Equal(RdpAudioMode.Remote, resolved.RdpAudioMode);
        Assert.True(resolved.RdpAdminSession);
    }

    [Fact]
    public async Task ChildOverrides_KeepOwnValues()
    {
        var s = Session(await PreviewFolders(), "enfant-propre").Settings;

        Assert.Equal(3391, s.Port);
        Assert.Equal(1024, s.RdpWidth);
        Assert.Equal(768, s.RdpHeight);
        Assert.Equal(16, s.RdpColorDepth);
        Assert.False(s.RdpUseNla);
        Assert.False(s.RdpRedirectDrives);
        Assert.True(s.RdpRedirectClipboard);
        Assert.Equal(RdpAudioMode.Local, s.RdpAudioMode);
        Assert.False(s.RdpAdminSession);
    }

    [Fact]
    public async Task Gcm_ProtectedFile_RequiresPassword()
    {
        var path = WriteProtected("pw-fichier");

        var ex = await Assert.ThrowsAsync<ImportPasswordRequiredException>(
            () => _importer.PreviewAsync(path, new ImportOptions(), _protector));
        Assert.False(ex.WasWrongPassword);

        var preview = await _importer.PreviewAsync(path, new ImportOptions("pw-fichier"), _protector);
        Assert.Equal("S3cret!é", _protector.Reveal(Session(preview, "srv-web").Settings.PasswordEnc));
    }

    [Fact]
    public async Task Gcm_ProtectedFile_WrongPassword_Flagged()
    {
        var path = WriteProtected("pw-fichier");

        var ex = await Assert.ThrowsAsync<ImportPasswordRequiredException>(
            () => _importer.PreviewAsync(path, new ImportOptions("mauvais"), _protector));

        Assert.True(ex.WasWrongPassword);
    }

    private string WriteProtected(string password) =>
        WriteGcm(password, t => t.Replace("{{ENC:ThisIsNotProtected}}", "{{ENC:ThisIsProtected}}"));

    [Fact]
    public async Task LegacyCbc_ImportsPasswords()
    {
        var path = Path.Combine(_dir, "legacy.xml");
        File.WriteAllText(path, MremoteNgTestEncryptor.ExpandLegacy(Template("confCons-legacy.template.xml"), "mR3m"));

        var preview = await _importer.PreviewAsync(path, new ImportOptions(), _protector);

        Assert.Equal("LegacyPw!", _protector.Reveal(Session(preview, "legacy-ssh").Settings.PasswordEnc));
        Assert.Equal("Autre", _protector.Reveal(Session(preview, "legacy-rdp").Settings.PasswordEnc));
        Assert.Equal(RdpResolutionMode.FitToWindow, Session(preview, "legacy-rdp").Settings.RdpResolutionMode);
        Assert.Equal(32, Session(preview, "legacy-rdp").Settings.RdpColorDepth);
    }

    [Fact]
    public async Task InheritFlags_MapToNull()
    {
        var preview = await _importer.PreviewAsync(WriteGcm(), new ImportOptions(), _protector);

        var child = Session(preview, "heritier");
        Assert.Null(child.Settings.Username);
        Assert.Null(child.Settings.Domain);
        Assert.Null(child.Settings.PasswordEnc);
        Assert.Null(child.Settings.Port);
        var sub = Assert.IsType<FolderNode>(Flatten(preview.Root).Single(n => n.Name == "Sous-dossier"));
        Assert.Null(sub.Settings.Username);
        Assert.Null(sub.Settings.PasswordEnc);
    }

    [Fact]
    public async Task UnsupportedProtocol_ReportedIgnored()
    {
        var preview = await _importer.PreviewAsync(WriteGcm(), new ImportOptions(), _protector);

        var ignored = Assert.Single(preview.Items, i => i.Status == ImportItemStatus.Ignored);
        Assert.Equal("vnc-poste", ignored.Name);
        Assert.Equal("Protocole VNC non pris en charge", ignored.Reason);
        Assert.Null(ignored.NodeId);
        Assert.DoesNotContain(Flatten(preview.Root), n => n.Name == "vnc-poste");
    }

    [Fact]
    public async Task Commit_AddsCopyUnderTarget_AndHonorsExclusions()
    {
        var preview = await _importer.PreviewAsync(WriteGcm(), new ImportOptions(), _protector);
        var target = new FolderNode { Name = "Cible" };
        var web = Session(preview, "srv-web");

        var report = new ImportService([_importer]).Commit(preview, target, new HashSet<Guid> { web.Id });

        Assert.Equal(4, report.ImportedSessions);
        Assert.Equal(2, report.ImportedFolders);
        Assert.Single(report.Ignored);
        Assert.Equal(target.Id, report.ImportedRootId);
        Assert.DoesNotContain(target.Children, n => n.Name.StartsWith("Import mRemoteNG", StringComparison.Ordinal));
        Assert.Equal(preview.Root.Children.Select(n => n.Name).Where(n => n != "srv-web"), target.Children.Select(n => n.Name));
        Assert.All(target.Children, n => Assert.Same(target, n.Parent));
        Assert.DoesNotContain(Flatten(target), n => n.Name == "srv-web");
    }
}
