namespace Thor.Core;

public static class AppPaths
{
    /// <summary>Variable d'environnement qui isole toutes les données (tests, instance portable) dans un seul dossier.</summary>
    public const string DataDirectoryVariable = "THOR_DATA_DIR";

    private static readonly string? IsolatedRoot = Environment.GetEnvironmentVariable(DataDirectoryVariable) is { Length: > 0 } dir
        ? Path.GetFullPath(dir)
        : null;

    public static string RoamingDirectory { get; } = IsolatedRoot is not null
        ? Path.Combine(IsolatedRoot, "roaming")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Thor");

    public static string LocalDirectory { get; } = IsolatedRoot is not null
        ? Path.Combine(IsolatedRoot, "local")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Thor");
    public static string LogsDirectory { get; } = Path.Combine(LocalDirectory, "logs");
    public static string WebView2DataDirectory { get; } = Path.Combine(LocalDirectory, "WebView2");
    public static string BackupsDirectory { get; } = Path.Combine(RoamingDirectory, "backups");
    public static string SettingsFile { get; } = Path.Combine(RoamingDirectory, "settings.json");
    public static string DefaultSessionsFile { get; } = Path.Combine(RoamingDirectory, "sessions.json");
    public static string RememberedKeyFile { get; } = Path.Combine(RoamingDirectory, "masterkey.dpapi");
    public static string MobaXtermTypesOverrideFile { get; } = Path.Combine(RoamingDirectory, "mobaxterm-types.json");
    public static string TempDirectory { get; } = IsolatedRoot is not null ? Path.Combine(IsolatedRoot, "temp") : Path.Combine(Path.GetTempPath(), "Thor");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(RoamingDirectory);
        Directory.CreateDirectory(LocalDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(TempDirectory);
    }
}
