using System.Diagnostics.CodeAnalysis;
using MremoteLP.Core.Model;

namespace MremoteLP.Core.QuickConnect;

public static class QuickConnectParser
{
    private const string PrefixError = "Préfixe requis : ssh, rdp, http:// ou https://";

    public static bool TryParse(string input, [NotNullWhen(true)] out QuickConnectRequest? request, out string? error)
    {
        request = null;
        error = null;
        var text = (input ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            error = PrefixError;
            return false;
        }

        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return TryParseWeb(text, out request, out error);
        }

        var space = text.IndexOfAny([' ', '\t']);
        if (space <= 0)
        {
            error = PrefixError;
            return false;
        }

        var prefix = text[..space];
        var rest = text[(space + 1)..].Trim();
        ProtocolKind kind;
        if (prefix.Equals("ssh", StringComparison.OrdinalIgnoreCase))
        {
            kind = ProtocolKind.Ssh;
        }
        else if (prefix.Equals("rdp", StringComparison.OrdinalIgnoreCase))
        {
            kind = ProtocolKind.Rdp;
        }
        else
        {
            error = PrefixError;
            return false;
        }

        return TryParseHostTarget(kind, rest, out request, out error);
    }

    private static bool TryParseHostTarget(ProtocolKind kind, string rest, out QuickConnectRequest? request, out string? error)
    {
        request = null;
        error = null;
        if (rest.Length == 0)
        {
            error = "Hôte manquant après le préfixe.";
            return false;
        }

        string? user = null;
        string? domain = null;
        var hostPart = rest;
        var at = rest.LastIndexOf('@');
        if (at >= 0)
        {
            var userPart = rest[..at];
            hostPart = rest[(at + 1)..];
            if (userPart.Length == 0)
            {
                error = "Nom d'utilisateur vide avant « @ ».";
                return false;
            }

            var slash = userPart.IndexOf('\\');
            if (kind == ProtocolKind.Rdp && slash >= 0)
            {
                domain = slash > 0 ? userPart[..slash] : null;
                user = userPart[(slash + 1)..];
            }
            else
            {
                user = userPart;
            }
        }

        if (!TrySplitHostPort(hostPart, out var host, out var port, out error))
        {
            return false;
        }

        request = new QuickConnectRequest(kind, host, port, user, domain, null, null);
        return true;
    }

    private static bool TrySplitHostPort(string value, out string host, out int? port, out string? error)
    {
        host = string.Empty;
        port = null;
        error = null;
        var portText = string.Empty;
        var hasColon = false;
        if (value.StartsWith('['))
        {
            var close = value.IndexOf(']');
            if (close < 0)
            {
                error = "Adresse IPv6 invalide : « ] » manquant.";
                return false;
            }

            host = value[1..close];
            var after = value[(close + 1)..];
            if (after.Length > 0)
            {
                if (!after.StartsWith(':'))
                {
                    error = "Adresse invalide après l'adresse IPv6.";
                    return false;
                }

                hasColon = true;
                portText = after[1..];
            }
        }
        else
        {
            var colons = value.Count(c => c == ':');
            if (colons > 1)
            {
                error = "Adresse IPv6 : placez-la entre crochets, par exemple [::1]:22.";
                return false;
            }

            if (colons == 1)
            {
                var idx = value.IndexOf(':');
                host = value[..idx];
                portText = value[(idx + 1)..];
                hasColon = true;
            }
            else
            {
                host = value;
            }
        }

        if (host.Length == 0 || host.Any(c => char.IsWhiteSpace(c) || c is '/' or '\\' or '@'))
        {
            error = "Hôte manquant ou invalide.";
            return false;
        }

        if (hasColon)
        {
            if (!int.TryParse(portText, out var p) || p is < 1 or > 65535)
            {
                error = $"Port invalide : « {portText} » (attendu : 1 à 65535).";
                return false;
            }

            port = p;
        }

        return true;
    }

    private static bool TryParseWeb(string text, out QuickConnectRequest? request, out string? error)
    {
        request = null;
        error = null;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            error = "Adresse web invalide.";
            return false;
        }

        int? port = uri.IsDefaultPort ? null : uri.Port;
        var path = uri.PathAndQuery;
        request = new QuickConnectRequest(
            ProtocolKind.Web,
            uri.DnsSafeHost,
            port,
            null,
            null,
            uri.Scheme.ToLowerInvariant(),
            path is "" or "/" ? null : path);
        return true;
    }
}
