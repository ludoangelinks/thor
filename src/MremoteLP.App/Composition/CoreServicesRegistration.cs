using MremoteLP.Core;
using MremoteLP.Core.Import;
using MremoteLP.Core.Import.MobaXterm;
using MremoteLP.Core.Import.MremoteNg;
using MremoteLP.Core.Inheritance;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Security;
using MremoteLP.Protocols;

namespace MremoteLP.App.Composition;

/// <summary>Seul endroit qui instancie les classes concrètes de Core et Protocols.</summary>
internal static class CoreServicesRegistration
{
    public static void Register(AppHost host)
    {
        var settings = new AppSettingsStore(AppPaths.SettingsFile);
        var store = new JsonSessionStore(AppPaths.BackupsDirectory);
        var vault = new SecretVault(store, AppPaths.RememberedKeyFile);

        host.Add<IAppSettingsStore>(settings);
        host.Add<ISessionStore>(store);
        host.Add<ISecretProtector>(vault);
        host.Add<IMasterPasswordService>(vault);
        host.Add<IInheritanceResolver>(new InheritanceResolver(store));
        host.Add<IFingerprintStore>(new FingerprintStore(store));
        host.Add(ProtocolRegistry.DiscoverFrom(typeof(IProtocolFactory).Assembly));
        host.Add<ITunnelManager>(new TunnelManager());
        host.Add<ITransferQueue>(new TransferQueue());
        host.Add<ILatencyProbe>(new TcpLatencyProbe());
        host.Add<IWebView2EnvironmentProvider>(new WebView2EnvironmentProvider(AppPaths.WebView2DataDirectory));
        host.Add<IImportService>(new ImportService(
        [
            new MremoteNgImporter(),
            new MobaXtermImporter(MobaXtermTypeTable.LoadOrDefault(AppPaths.MobaXtermTypesOverrideFile)),
        ]));
    }
}
