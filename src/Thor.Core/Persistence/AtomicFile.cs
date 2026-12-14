using System.Security.Cryptography;

namespace Thor.Core.Persistence;

/// <summary>Écriture atomique : fichier temporaire voisin puis File.Replace / File.Move.</summary>
public static class AtomicFile
{
    public static async Task WriteAllBytesAsync(string path, byte[] data, CancellationToken ct = default)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough | FileOptions.Asynchronous))
            {
                await stream.WriteAsync(data, ct).ConfigureAwait(false);
                await stream.FlushAsync(ct).ConfigureAwait(false);
            }

            await CommitAsync(temp, path, ct).ConfigureAwait(false);
        }
        catch
        {
            // le temporaire n'est effacé que si la cible existe encore : sinon c'est la seule copie des données
            if (File.Exists(path))
            {
                try
                {
                    File.Delete(temp);
                }
                catch (Exception)
                {
                }
            }

            throw;
        }
    }

    private const int CommitAttempts = 8;

    /// <summary>
    /// Remplace la cible par le temporaire. Un antivirus, l'indexation ou OneDrive peuvent tenir la cible ouverte un
    /// instant (« Impossible de déplacer le fichier de remplacement ») : on réessaie, et si Windows a déjà écarté
    /// l'ancienne cible, on termine en déplaçant simplement le temporaire.
    /// </summary>
    private static async Task CommitAsync(string temp, string path, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Replace(temp, path, null, true);
                }
                else
                {
                    File.Move(temp, path);
                }

                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < CommitAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), ct).ConfigureAwait(false);
            }
        }
    }

    public static string Sha256Hex(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
}
