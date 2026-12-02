using System.Globalization;
using System.Text.RegularExpressions;

namespace MremoteLP.Core.Persistence;

/// <summary>Sauvegardes backups\sessions-yyyyMMdd-HHmmss-fff.json (rotation) et sauvegardes pré-migration (non purgées).</summary>
public sealed partial class BackupManager(string directory, int maxBackups = 10)
{
    public string Directory { get; } = directory;

    public string CreateBackup(string sourceFile)
    {
        var path = UniquePath(static ts => $"sessions-{ts:yyyyMMdd-HHmmss-fff}.json");
        File.Copy(sourceFile, path, false);
        Prune();
        return path;
    }

    public string CreatePreMigrationBackup(string sourceFile, int fromVersion)
    {
        var path = UniquePath(ts => $"sessions-premigration-v{fromVersion.ToString(CultureInfo.InvariantCulture)}-{ts:yyyyMMdd-HHmmss-fff}.json");
        File.Copy(sourceFile, path, false);
        return path;
    }

    /// <summary>Sauvegardes régulières, la plus récente d'abord.</summary>
    public IReadOnlyList<string> List()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return [];
        }

        return System.IO.Directory.EnumerateFiles(Directory, "sessions-*.json")
            .Where(f => NamePattern().IsMatch(Path.GetFileName(f)))
            .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal)
            .ToList();
    }

    private string UniquePath(Func<DateTime, string> nameFor)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var ts = DateTime.Now;
        string path;
        while (File.Exists(path = Path.Combine(Directory, nameFor(ts))))
        {
            ts = ts.AddMilliseconds(1);
        }

        return path;
    }

    private void Prune()
    {
        foreach (var old in List().Skip(maxBackups))
        {
            try
            {
                File.Delete(old);
            }
            catch (Exception)
            {
            }
        }
    }

    [GeneratedRegex(@"^sessions-\d{8}-\d{6}-\d{3}\.json$")]
    private static partial Regex NamePattern();
}
