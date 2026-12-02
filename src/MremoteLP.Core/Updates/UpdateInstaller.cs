using System.Security.Cryptography;

namespace MremoteLP.Core.Updates;

public sealed class UpdateInstaller
{
    public UpdateInstaller(string exePath)
    {
        ExePath = exePath;
    }

    public string ExePath { get; }

    public string NewPath => ExePath + ".new";

    public string OldPath => ExePath + ".old";

    public bool CanWriteDirectory()
    {
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(ExePath));
            if (string.IsNullOrEmpty(dir))
            {
                return false;
            }

            var probe = Path.Combine(dir, ".write-probe-" + Guid.NewGuid().ToString("N"));
            File.WriteAllBytes(probe, [0]);
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public async Task DownloadAsync(HttpClient http, ReleaseInfo release, IProgress<double>? progress, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, release.AssetUrl);
            request.Headers.TryAddWithoutValidation("User-Agent", GitHubReleaseClient.UserAgent);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new UpdateException($"Téléchargement impossible (HTTP {(int)response.StatusCode}).");
            }

            var total = release.AssetSize > 0 ? release.AssetSize : response.Content.Headers.ContentLength ?? 0;
            long written = 0;
            using var sha = SHA256.Create();
            await using (var src = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var dst = new FileStream(NewPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await src.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    sha.TransformBlock(buffer, 0, read, null, 0);
                    written += read;
                    if (total > 0)
                    {
                        progress?.Report(Math.Min(1.0, (double)written / total));
                    }
                }

                sha.TransformFinalBlock([], 0, 0);
            }

            if (written != release.AssetSize)
            {
                throw new UpdateException(
                    $"Taille du fichier téléchargé incorrecte ({written} octets au lieu de {release.AssetSize}).");
            }

            if (release.Sha256Hex is not null)
            {
                var actual = Convert.ToHexString(sha.Hash!).ToLowerInvariant();
                if (!string.Equals(actual, release.Sha256Hex, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UpdateException("Somme de contrôle SHA-256 invalide : fichier corrompu ou altéré.");
                }
            }

            progress?.Report(1.0);
        }
        catch (OperationCanceledException)
        {
            TryDelete(NewPath);
            throw;
        }
        catch (UpdateException)
        {
            TryDelete(NewPath);
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            TryDelete(NewPath);
            throw new UpdateException("Échec du téléchargement de la mise à jour.", ex);
        }
    }

    public void Swap()
    {
        try
        {
            if (File.Exists(OldPath))
            {
                File.Delete(OldPath);
            }

            File.Move(ExePath, OldPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UpdateException("Impossible de remplacer l'exécutable actuel.", ex);
        }

        try
        {
            File.Move(NewPath, ExePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Move(OldPath, ExePath);
            }
            catch (Exception)
            {
                // restauration impossible : signalée par l'exception ci-dessous
            }

            throw new UpdateException("Impossible d'installer la nouvelle version.", ex);
        }
    }

    public static void CleanupOld(string exePath)
    {
        TryDelete(exePath + ".old");
        TryDelete(exePath + ".new");
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
