using System.Net;
using System.Text.Json;

namespace MremoteLP.Core.Updates;

public static class GitHubReleaseParser
{
    public const string DefaultAssetName = "Thor.exe";

    public const string LegacyAssetName = "MremoteLP.exe";

    public static ReleaseInfo? Parse(string json, string assetName = DefaultAssetName)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (Bool(root, "draft") || Bool(root, "prerelease"))
        {
            return null;
        }

        var tag = Str(root, "tag_name");
        if (!SemVersionComparer.TryParse(tag, out var version))
        {
            return null;
        }

        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        string[] candidates = string.Equals(assetName, DefaultAssetName, StringComparison.OrdinalIgnoreCase)
            ? [DefaultAssetName, LegacyAssetName]
            : [assetName];
        foreach (var candidate in candidates)
        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var name = Str(asset, "name");
            if (!string.Equals(name, candidate, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var url = Str(asset, "browser_download_url");
            if (string.IsNullOrEmpty(url))
            {
                continue;
            }

            long size = 0;
            if (asset.TryGetProperty("size", out var sz) && sz.ValueKind == JsonValueKind.Number)
            {
                size = sz.GetInt64();
            }

            string? sha = null;
            var digest = Str(asset, "digest");
            const string prefix = "sha256:";
            if (digest is not null && digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var hex = digest[prefix.Length..].Trim().ToLowerInvariant();
                if (hex.Length > 0)
                {
                    sha = hex;
                }
            }

            return new ReleaseInfo(
                tag!,
                version,
                Str(root, "name") ?? tag!,
                Str(root, "body") ?? string.Empty,
                Str(root, "html_url") ?? string.Empty,
                name!,
                url,
                size,
                sha);
        }

        return null;
    }

    private static string? Str(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Bool(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.True;
}

public sealed class GitHubReleaseClient
{
    public const string UserAgent = "MremoteLP-Updater";

    private readonly HttpClient _http;
    private readonly string _repository;

    public GitHubReleaseClient(HttpClient http, string repository = "ludoangelinks/thor")
    {
        _http = http;
        _repository = repository;
    }

    public async Task<ReleaseInfo?> GetLatestAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"https://api.github.com/repos/{_repository}/releases/latest");
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new UpdateException("Impossible de contacter GitHub pour vérifier les mises à jour.", ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new UpdateException("Limite de requêtes GitHub atteinte, réessayez plus tard.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new UpdateException(
                    $"GitHub a répondu avec une erreur inattendue ({(int)response.StatusCode}).");
            }

            try
            {
                var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                return GitHubReleaseParser.Parse(json);
            }
            catch (JsonException ex)
            {
                throw new UpdateException("Réponse GitHub invalide.", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new UpdateException("Lecture de la réponse GitHub impossible.", ex);
            }
        }
    }
}
