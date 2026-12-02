namespace Thor.Core.Model;

/// <summary>Adresse web complète saisie dans le champ hôte (« https://hôte:port/chemin »).</summary>
public sealed record WebAddress(string Scheme, string Host, int Port, bool IsDefaultPort, string? Path)
{
    /// <summary>Faux si le texte n'est pas une URL http(s) avec schéma explicite (un simple nom d'hôte reste tel quel).</summary>
    public static bool TryParse(string? text, out WebAddress? address)
    {
        address = null;
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value) || !value.Contains("://", StringComparison.Ordinal)
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        var path = uri.PathAndQuery is "" or "/" ? null : uri.PathAndQuery;
        address = new WebAddress(uri.Scheme, uri.IdnHost, uri.Port, uri.IsDefaultPort, path);
        return true;
    }

    /// <summary>Range l'adresse dans les champs de la session : hôte seul, schéma, port (sauf port par défaut) et chemin.</summary>
    public void ApplyTo(SessionNode session)
    {
        session.Host = Host;
        session.Settings.WebScheme = Scheme;
        session.Settings.Port = IsDefaultPort ? null : Port;
        if (Path is not null)
        {
            session.Settings.WebPath = Path;
        }
    }
}
