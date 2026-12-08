using System.Reflection;
using Thor.Core.Model;
using Thor.Core.Persistence;
using Thor.Core.QuickConnect;

namespace Thor.Core.Inheritance;

/// <summary>Résolution : session -> dossiers parents -> racine, profil d'identifiants par niveau, puis valeurs par défaut.</summary>
public sealed class InheritanceResolver(ISessionStore store) : IInheritanceResolver
{
    private static readonly Dictionary<string, PropertyInfo> SettingsProps =
        typeof(ConnectionSettings).GetProperties().ToDictionary(p => p.Name);

    private static readonly Dictionary<string, PropertyInfo> ProfileProps =
        typeof(CredentialProfile).GetProperties().ToDictionary(p => p.Name);

    public ResolvedSession Resolve(SessionNode session) => ResolveCore(session, session.Id);

    public ResolvedSession ResolveAdHoc(QuickConnectRequest request)
    {
        var settings = new ConnectionSettings
        {
            Port = request.Port,
            Username = request.Username,
            Domain = request.Domain,
            WebScheme = request.WebScheme,
            WebPath = request.WebPath,
        };
        var temp = new SessionNode
        {
            Id = Guid.Empty,
            Name = request.DisplayName,
            Protocol = request.Protocol,
            Host = request.Host,
            Settings = settings,
            Parent = store.Document.Root,
        };
        return ResolveCore(temp, Guid.Empty);
    }

    public InheritedValue GetInheritedValue(TreeNode node, string fieldName) => Lookup(node, fieldName, true);

    private ResolvedSession ResolveCore(SessionNode s, Guid id)
    {
        var sources = new Dictionary<string, InheritanceSource>();

        T Get<T>(string field)
        {
            var found = Lookup(s, field, false);
            sources[field] = found.Source;
            return (T)found.Value!;
        }

        T? GetNullable<T>(string field)
        {
            var found = Lookup(s, field, false);
            sources[field] = found.Source;
            return (T?)found.Value;
        }

        foreach (var field in InheritableFields.All)
        {
            sources[field] = Lookup(s, field, false).Source;
        }

        var resolved = new ResolvedSession(
            id,
            s.Name,
            s.Protocol,
            s.Host,
            Get<int>(nameof(ConnectionSettings.Port)),
            GetNullable<string>(nameof(ConnectionSettings.Username)),
            GetNullable<string>(nameof(ConnectionSettings.Domain)),
            GetNullable<string>(nameof(ConnectionSettings.PasswordEnc)),
            NearestProfileId(s),
            GetNullable<string>(nameof(ConnectionSettings.PrivateKeyPath)),
            GetNullable<string>(nameof(ConnectionSettings.PrivateKeyPassphraseEnc)),
            Get<SshAuthMethod>(nameof(ConnectionSettings.SshAuthMethod)),
            Get<int>(nameof(ConnectionSettings.SshKeepAliveSeconds)),
            Get<string>(nameof(ConnectionSettings.SshTerminalType)),
            [.. Get<List<Guid>>(nameof(ConnectionSettings.JumpHostChain))],
            [.. s.Tunnels],
            Get<RdpResolutionMode>(nameof(ConnectionSettings.RdpResolutionMode)),
            Get<int>(nameof(ConnectionSettings.RdpWidth)),
            Get<int>(nameof(ConnectionSettings.RdpHeight)),
            Get<int>(nameof(ConnectionSettings.RdpColorDepth)),
            Get<bool>(nameof(ConnectionSettings.RdpUseNla)),
            Get<bool>(nameof(ConnectionSettings.RdpRedirectClipboard)),
            Get<bool>(nameof(ConnectionSettings.RdpRedirectDrives)),
            Get<RdpAudioMode>(nameof(ConnectionSettings.RdpAudioMode)),
            Get<bool>(nameof(ConnectionSettings.RdpAdminSession)),
            Get<bool>(nameof(ConnectionSettings.RdpStartFullScreen)),
            Get<string>(nameof(ConnectionSettings.WebScheme)),
            Get<string>(nameof(ConnectionSettings.WebPath)),
            GetNullable<string>(nameof(ConnectionSettings.Color)),
            sources,
            GetNullable<string>(nameof(ConnectionSettings.RdpLoadBalanceInfo)),
            Get<RdpGatewayUsage>(nameof(ConnectionSettings.RdpGatewayUsage)),
            GetNullable<string>(nameof(ConnectionSettings.RdpGatewayHostname)),
            Get<RdpGatewayCredentialsMode>(nameof(ConnectionSettings.RdpGatewayCredentials)),
            GetNullable<string>(nameof(ConnectionSettings.RdpGatewayUsername)),
            GetNullable<string>(nameof(ConnectionSettings.RdpGatewayDomain)),
            GetNullable<string>(nameof(ConnectionSettings.RdpGatewayPasswordEnc)));

        if (s.Protocol != ProtocolKind.Web || !WebAddress.TryParse(s.Host, out var url) || url is null)
        {
            return resolved;
        }

        return resolved with
        {
            Host = url.Host,
            Port = url.Port,
            WebScheme = url.Scheme,
            WebPath = url.Path ?? resolved.WebPath,
        };
    }

    private InheritedValue Lookup(TreeNode node, string field, bool skipOwnValue)
    {
        var isCredential = InheritableFields.CredentialFields.Contains(field);
        for (var level = node; level is not null; level = level.Parent)
        {
            var isStart = ReferenceEquals(level, node);
            if (!(isStart && skipOwnValue))
            {
                var own = SettingsProps[field].GetValue(level.Settings);
                if (field == nameof(ConnectionSettings.Port) && own is ConnectionDefaults.ProtocolDefaultPort)
                {
                    var where = isStart ? "valeur propre" : $"dossier « {level.Name} »";
                    return new InheritedValue(DefaultFor(node, field), new InheritanceSource(
                        isStart ? InheritanceSourceKind.Own : InheritanceSourceKind.Folder, level.Id, $"Port par défaut du protocole ({where})"));
                }

                if (own is not null)
                {
                    return new InheritedValue(own, isStart
                        ? new InheritanceSource(InheritanceSourceKind.Own, level.Id, "Valeur propre")
                        : new InheritanceSource(InheritanceSourceKind.Folder, level.Id, $"Dossier « {level.Name} »"));
                }
            }

            if (isCredential
                && level.Settings.CredentialProfileId is { } profileId
                && store.Document.FindProfile(profileId) is { } profile
                && ProfileProps[field].GetValue(profile) is { } fromProfile)
            {
                return new InheritedValue(fromProfile, new InheritanceSource(InheritanceSourceKind.Profile, profile.Id, $"Profil « {profile.Name} »"));
            }
        }

        return new InheritedValue(DefaultFor(node, field), new InheritanceSource(InheritanceSourceKind.Default, null, "Valeur par défaut"));
    }

    private Guid? NearestProfileId(TreeNode node)
    {
        for (var level = node; level is not null; level = level.Parent)
        {
            if (level.Settings.CredentialProfileId is { } id && store.Document.FindProfile(id) is not null)
            {
                return id;
            }
        }

        return null;
    }

    private object? DefaultFor(TreeNode node, string field) => field switch
    {
        nameof(ConnectionSettings.Port) => ConnectionDefaults.DefaultPort(
            (node as SessionNode)?.Protocol ?? ProtocolKind.Ssh,
            Lookup(node, nameof(ConnectionSettings.WebScheme), false).Value as string),
        nameof(ConnectionSettings.SshAuthMethod) => ConnectionDefaults.SshAuth,
        nameof(ConnectionSettings.SshKeepAliveSeconds) => ConnectionDefaults.SshKeepAliveSeconds,
        nameof(ConnectionSettings.SshTerminalType) => ConnectionDefaults.SshTerminalType,
        nameof(ConnectionSettings.JumpHostChain) => new List<Guid>(),
        nameof(ConnectionSettings.RdpResolutionMode) => ConnectionDefaults.RdpResolution,
        nameof(ConnectionSettings.RdpWidth) => ConnectionDefaults.RdpWidth,
        nameof(ConnectionSettings.RdpHeight) => ConnectionDefaults.RdpHeight,
        nameof(ConnectionSettings.RdpColorDepth) => ConnectionDefaults.RdpColorDepth,
        nameof(ConnectionSettings.RdpUseNla) => ConnectionDefaults.RdpUseNla,
        nameof(ConnectionSettings.RdpRedirectClipboard) => ConnectionDefaults.RdpRedirectClipboard,
        nameof(ConnectionSettings.RdpRedirectDrives) => ConnectionDefaults.RdpRedirectDrives,
        nameof(ConnectionSettings.RdpAudioMode) => ConnectionDefaults.RdpAudio,
        nameof(ConnectionSettings.RdpAdminSession) => ConnectionDefaults.RdpAdminSession,
        nameof(ConnectionSettings.RdpStartFullScreen) => ConnectionDefaults.RdpStartFullScreen,
        nameof(ConnectionSettings.RdpGatewayUsage) => ConnectionDefaults.RdpGatewayUsage,
        nameof(ConnectionSettings.RdpGatewayCredentials) => ConnectionDefaults.RdpGatewayCredentials,
        nameof(ConnectionSettings.WebScheme) => ConnectionDefaults.WebScheme,
        nameof(ConnectionSettings.WebPath) => ConnectionDefaults.WebPath,
        _ => null,
    };
}
