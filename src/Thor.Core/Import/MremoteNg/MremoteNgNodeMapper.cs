using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Thor.Core.Model;
using Thor.Core.Security;

namespace Thor.Core.Import.MremoteNg;

/// <summary>Convertit les nœuds XML mRemoteNG en FolderNode/SessionNode et collecte le rapport.</summary>
internal sealed partial class MremoteNgNodeMapper(MremoteNgCrypto crypto, ISecretProtector protector)
{
    private readonly List<ImportItem> _items = [];

    public IReadOnlyList<ImportItem> Items => _items;

    public void MapChildren(XElement parent, FolderNode target, string path, CancellationToken ct)
    {
        foreach (var element in parent.Elements().Where(e => e.Name.LocalName == "Node"))
        {
            ct.ThrowIfCancellationRequested();
            var name = Attr(element, "Name") ?? "Sans nom";
            var itemPath = path.Length == 0 ? name : path + "\\" + name;
            var type = Attr(element, "Type");
            if (string.Equals(type, "Container", StringComparison.OrdinalIgnoreCase))
            {
                var folder = MapFolder(element, name, out var folderWarning);
                _items.Add(new ImportItem(itemPath, name, type, null, null,
                    folderWarning is null ? ImportItemStatus.Imported : ImportItemStatus.Warning, folderWarning, folder.Id));
                target.Children.Add(folder);
                folder.Parent = target;
                MapChildren(element, folder, itemPath, ct);
            }
            else if (string.Equals(type, "Connection", StringComparison.OrdinalIgnoreCase))
            {
                var session = MapSession(element, name, itemPath, target);
                if (session is not null)
                {
                    target.Children.Add(session);
                    session.Parent = target;
                }
            }
        }
    }

    private FolderNode MapFolder(XElement e, string name, out string? warning)
    {
        var folder = new FolderNode { Name = name, IsExpanded = true };
        warning = MapCommon(e, folder.Settings);
        warning = Combine(warning, MapRdp(e, folder.Settings));
        return folder;
    }

    private string? MapCommon(XElement e, ConnectionSettings s)
    {
        if (!Inherits(e, "Port") && int.TryParse(Attr(e, "Port"), out var port) && port is > 0 and <= 65535)
        {
            s.Port = port;
        }

        if (!Inherits(e, "Username"))
        {
            s.Username = NullIfEmpty(Attr(e, "Username"));
        }

        if (!Inherits(e, "Domain"))
        {
            s.Domain = NullIfEmpty(Attr(e, "Domain"));
        }

        string? warning = null;
        if (!Inherits(e, "Password"))
        {
            s.PasswordEnc = ProtectPassword(e, out warning);
        }

        return warning;
    }

    private SessionNode? MapSession(XElement e, string name, string path, FolderNode parent)
    {
        var protocolText = Attr(e, "Protocol");
        var host = Attr(e, "Hostname")?.Trim() ?? string.Empty;
        var kind = MapProtocol(protocolText, out var scheme);
        if (kind is null)
        {
            _items.Add(new ImportItem(path, name, protocolText, null, host, ImportItemStatus.Ignored,
                $"Protocole {protocolText ?? "inconnu"} non pris en charge", null));
            return null;
        }

        var session = new SessionNode
        {
            Name = name,
            Protocol = kind.Value,
            Host = host,
            IsFavorite = string.Equals(Attr(e, "Favorite"), "true", StringComparison.OrdinalIgnoreCase),
            Notes = NullIfEmpty(Attr(e, "Descr")),
        };
        var s = session.Settings;
        var warning = MapCommon(e, s);
        if (kind == ProtocolKind.Web)
        {
            s.WebScheme = scheme;
        }
        else if (kind == ProtocolKind.Rdp)
        {
            warning = Combine(warning, MapRdp(e, s));
        }

        _items.Add(new ImportItem(path, name, protocolText, kind, host,
            warning is null ? ImportItemStatus.Imported : ImportItemStatus.Warning, warning, session.Id));
        return session;
    }

    private string? MapRdp(XElement e, ConnectionSettings s)
    {
        if (!Inherits(e, "Resolution"))
        {
            var res = Attr(e, "Resolution");
            var match = res is null ? null : ResolutionRegex().Match(res);
            if (match is { Success: true })
            {
                s.RdpResolutionMode = RdpResolutionMode.Fixed;
                s.RdpWidth = int.Parse(match.Groups[1].Value);
                s.RdpHeight = int.Parse(match.Groups[2].Value);
            }
            else if (string.Equals(res, "Fullscreen", StringComparison.OrdinalIgnoreCase))
            {
                s.RdpResolutionMode = RdpResolutionMode.FullScreen;
            }
            else if (string.Equals(res, "FitToWindow", StringComparison.OrdinalIgnoreCase)
                || string.Equals(res, "SmartSize", StringComparison.OrdinalIgnoreCase))
            {
                s.RdpResolutionMode = RdpResolutionMode.FitToWindow;
            }
        }

        if (!Inherits(e, "Colors"))
        {
            var digits = new string((Attr(e, "Colors") ?? string.Empty).Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var depth) && depth is 8 or 15 or 16 or 24 or 32)
            {
                s.RdpColorDepth = depth;
            }
        }

        if (!Inherits(e, "UseCredSsp") && TryBool(Attr(e, "UseCredSsp"), out var nla))
        {
            s.RdpUseNla = nla;
        }

        if (!Inherits(e, "RedirectDiskDrives") && TryBool(Attr(e, "RedirectDiskDrives"), out var drives))
        {
            s.RdpRedirectDrives = drives;
        }

        if (!Inherits(e, "RedirectClipboard") && TryBool(Attr(e, "RedirectClipboard"), out var clip))
        {
            s.RdpRedirectClipboard = clip;
        }

        if (!Inherits(e, "ConnectToConsole") && TryBool(Attr(e, "ConnectToConsole"), out var admin))
        {
            s.RdpAdminSession = admin;
        }

        if (!Inherits(e, "RedirectSound"))
        {
            s.RdpAudioMode = Attr(e, "RedirectSound")?.ToLowerInvariant() switch
            {
                "bringtothiscomputer" => RdpAudioMode.Local,
                "leaveatremotecomputer" => RdpAudioMode.Remote,
                "donotplay" => RdpAudioMode.None,
                _ => null,
            };
        }

        return MapGateway(e, s);
    }

    // Broker (LoadBalanceInfo) et passerelle RD Gateway ; vide = null, drapeaux Inherit* respectés.
    private string? MapGateway(XElement e, ConnectionSettings s)
    {
        string? warning = null;
        if (!Inherits(e, "LoadBalanceInfo"))
        {
            s.RdpLoadBalanceInfo = NullIfEmpty(Attr(e, "LoadBalanceInfo")?.Trim());
        }

        if (!Inherits(e, "RDGatewayUsageMethod"))
        {
            s.RdpGatewayUsage = Attr(e, "RDGatewayUsageMethod")?.Trim().ToLowerInvariant() switch
            {
                "never" => RdpGatewayUsage.Never,
                "always" => RdpGatewayUsage.Always,
                "detect" => RdpGatewayUsage.Detect,
                _ => null,
            };
        }

        if (!Inherits(e, "RDGatewayHostname"))
        {
            s.RdpGatewayHostname = NullIfEmpty(Attr(e, "RDGatewayHostname")?.Trim());
        }

        if (!Inherits(e, "RDGatewayUseConnectionCredentials"))
        {
            var mode = Attr(e, "RDGatewayUseConnectionCredentials")?.Trim().ToLowerInvariant();
            s.RdpGatewayCredentials = mode switch
            {
                "yes" => RdpGatewayCredentialsMode.SameAsSession,
                "no" => RdpGatewayCredentialsMode.Own,
                "smartcard" or "accesstoken" => RdpGatewayCredentialsMode.Prompt,
                _ => null,
            };
            if (mode is "smartcard" or "accesstoken")
            {
                warning = "Identifiants de passerelle par carte à puce / jeton non pris en charge — ils seront demandés à la connexion";
            }
        }

        if (!Inherits(e, "RDGatewayUsername"))
        {
            s.RdpGatewayUsername = NullIfEmpty(Attr(e, "RDGatewayUsername"));
        }

        if (!Inherits(e, "RDGatewayDomain"))
        {
            s.RdpGatewayDomain = NullIfEmpty(Attr(e, "RDGatewayDomain"));
        }

        if (!Inherits(e, "RDGatewayPassword"))
        {
            s.RdpGatewayPasswordEnc = ProtectPassword(e, out var pwWarning, "RDGatewayPassword");
            warning = Combine(warning, pwWarning is null ? null : "Mot de passe de la passerelle non déchiffrable — importé sans mot de passe");
        }

        return warning;
    }

    private static string? Combine(string? first, string? second) =>
        first is null ? second : second is null ? first : first + " ; " + second;

    // Chiffre immédiatement le mot de passe via le protecteur ; aucun clair conservé.
    private string? ProtectPassword(XElement e, out string? warning, string attribute = "Password")
    {
        warning = null;
        var encrypted = Attr(e, attribute);
        if (string.IsNullOrEmpty(encrypted))
        {
            return null;
        }

        byte[]? utf8 = null;
        char[]? chars = null;
        try
        {
            utf8 = crypto.DecryptBytes(encrypted);
            if (utf8.Length == 0)
            {
                return null;
            }

            chars = new char[Encoding.UTF8.GetCharCount(utf8)];
            Encoding.UTF8.GetChars(utf8, chars);
            return protector.Protect(chars);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException)
        {
            warning = "Mot de passe non déchiffrable — importé sans mot de passe";
            return null;
        }
        finally
        {
            if (utf8 is not null)
            {
                CryptographicOperations.ZeroMemory(utf8);
            }

            if (chars is not null)
            {
                Array.Clear(chars);
            }
        }
    }

    private static ProtocolKind? MapProtocol(string? protocol, out string? scheme)
    {
        scheme = null;
        switch (protocol?.Trim().ToUpperInvariant())
        {
            case "SSH1":
            case "SSH2":
                return ProtocolKind.Ssh;
            case "RDP":
                return ProtocolKind.Rdp;
            case "HTTP":
                scheme = "http";
                return ProtocolKind.Web;
            case "HTTPS":
                scheme = "https";
                return ProtocolKind.Web;
            default:
                return null;
        }
    }

    private static bool Inherits(XElement e, string field) =>
        string.Equals(Attr(e, "Inherit" + field), "true", StringComparison.OrdinalIgnoreCase);

    private static bool TryBool(string? value, out bool result)
    {
        result = false;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (bool.TryParse(value, out result))
        {
            return true;
        }

        result = !value.Equals("None", StringComparison.OrdinalIgnoreCase);
        return true;
    }

    private static string? Attr(XElement e, string name) => (string?)e.Attribute(name);

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    [GeneratedRegex(@"^Res(\d+)x(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ResolutionRegex();
}
