using Thor.Core.Import;
using Thor.Core.Import.MremoteNg;
using Thor.Core.Model;

namespace Thor.Tests.Import;

public class MremoteNgGatewayImportTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "thor-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeSecretProtector _protector = new();

    public MremoteNgGatewayImportTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    private const string Header =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?><mrng:Connections xmlns:mrng=\"http://mremoteng.org\" Name=\"Connections\" Export=\"false\" EncryptionEngine=\"AES\" BlockCipherMode=\"GCM\" KdfIterations=\"1000\" FullFileEncryption=\"false\" Protected=\"{{ENC:ThisIsNotProtected}}\" ConfVersion=\"2.6\">";

    private async Task<ImportPreview> Import(string nodes)
    {
        var path = Path.Combine(_dir, "confCons.xml");
        File.WriteAllText(path, MremoteNgTestEncryptor.ExpandGcm(Header + nodes + "</mrng:Connections>", "mR3m"));
        return await new MremoteNgImporter().PreviewAsync(path, new ImportOptions(), _protector);
    }

    private static SessionNode Only(ImportPreview p) => p.Root.Children.OfType<SessionNode>().Single();

    [Fact]
    public async Task Importe_passerelle_broker_et_rechiffre_le_mot_de_passe()
    {
        var p = await Import(
            "<Node Name=\"rds\" Type=\"Connection\" Hostname=\"10.0.0.9\" Protocol=\"RDP\" Port=\"3389\" LoadBalanceInfo=\"tsv://MS Terminal Services Plugin.1.Coll\" RDGatewayUsageMethod=\"Always\" RDGatewayHostname=\"gw.corp\" RDGatewayUseConnectionCredentials=\"No\" RDGatewayUsername=\"gwuser\" RDGatewayDomain=\"CORP\" RDGatewayPassword=\"{{ENC:GwPass1}}\" />");
        var s = Only(p).Settings;
        Assert.Equal("tsv://MS Terminal Services Plugin.1.Coll", s.RdpLoadBalanceInfo);
        Assert.Equal(RdpGatewayUsage.Always, s.RdpGatewayUsage);
        Assert.Equal("gw.corp", s.RdpGatewayHostname);
        Assert.Equal(RdpGatewayCredentialsMode.Own, s.RdpGatewayCredentials);
        Assert.Equal("gwuser", s.RdpGatewayUsername);
        Assert.Equal("CORP", s.RdpGatewayDomain);
        Assert.StartsWith("enc:v1:", s.RdpGatewayPasswordEnc);
        Assert.Equal("GwPass1", _protector.Reveal(s.RdpGatewayPasswordEnc));
    }

    [Fact]
    public async Task Detect_yes_et_chaines_vides()
    {
        var p = await Import(
            "<Node Name=\"a\" Type=\"Connection\" Hostname=\"h\" Protocol=\"RDP\" LoadBalanceInfo=\"\" RDGatewayUsageMethod=\"Detect\" RDGatewayHostname=\"\" RDGatewayUseConnectionCredentials=\"Yes\" RDGatewayUsername=\"\" RDGatewayPassword=\"\" />");
        var s = Only(p).Settings;
        Assert.Null(s.RdpLoadBalanceInfo);
        Assert.Equal(RdpGatewayUsage.Detect, s.RdpGatewayUsage);
        Assert.Null(s.RdpGatewayHostname);
        Assert.Equal(RdpGatewayCredentialsMode.SameAsSession, s.RdpGatewayCredentials);
        Assert.Null(s.RdpGatewayUsername);
        Assert.Null(s.RdpGatewayPasswordEnc);
    }

    [Fact]
    public async Task Smartcard_donne_prompt_avec_avertissement()
    {
        var p = await Import(
            "<Node Name=\"a\" Type=\"Connection\" Hostname=\"h\" Protocol=\"RDP\" RDGatewayUseConnectionCredentials=\"SmartCard\" />");
        Assert.Equal(RdpGatewayCredentialsMode.Prompt, Only(p).Settings.RdpGatewayCredentials);
        Assert.Contains(p.Items, i => i.Status == ImportItemStatus.Warning);
    }

    [Fact]
    public async Task Respecte_les_drapeaux_Inherit()
    {
        var p = await Import(
            "<Node Name=\"a\" Type=\"Connection\" Hostname=\"h\" Protocol=\"RDP\" RDGatewayUsageMethod=\"Always\" RDGatewayHostname=\"gw\" LoadBalanceInfo=\"x\" InheritRDGatewayUsageMethod=\"true\" InheritRDGatewayHostname=\"true\" InheritLoadBalanceInfo=\"true\" />");
        var s = Only(p).Settings;
        Assert.Null(s.RdpGatewayUsage);
        Assert.Null(s.RdpGatewayHostname);
        Assert.Null(s.RdpLoadBalanceInfo);
    }
}
