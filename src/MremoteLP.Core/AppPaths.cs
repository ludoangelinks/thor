namespace MremoteLP.Core;

public static class AppPaths
{
    public static string RoamingDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MremoteLP");
    public static string LocalDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MremoteLP");
    public static string LogsDirectory { get; } = Path.Combine(LocalDirectory, "logs");
    public static string WebView2DataDirectory { get; } = Path.Combine(LocalDirectory, "WebView2");
    public static string BackupsDirectory { get; } = Path.Combine(RoamingDirectory, "backups");
    public static string SettingsFile { get; } = Path.Combine(RoamingDirectory, "settings.json");
    public static string DefaultSessionsFile { get; } = Path.Combine(RoamingDirectory, "sessions.json");
    public static string RememberedKeyFile { get; } = Path.Combine(RoamingDirectory, "masterkey.dpapi");
    public static string MobaXtermTypesOverrideFile { get; } = Path.Combine(RoamingDirectory, "mobaxterm-types.json");
    public static string TempDirectory { get; } = Path.Combine(Path.GetTempPath(), "MremoteLP");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(RoamingDirectory);
        Directory.CreateDirectory(LocalDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(TempDirectory);
    }
}
