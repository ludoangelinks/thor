using System.Reflection;

namespace MremoteLP.App;

/// <summary>Version de l'application (Directory.Build.props), avec le commit git court s'il est connu.</summary>
public static class AppVersion
{
    private static readonly string Informational =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public static string Number { get; } = Informational.Split('+')[0];

    public static string Commit { get; } = ShortCommit(Informational);

    public static string Display { get; } = Commit.Length > 0 ? $"{Number} ({Commit})" : Number;

    public static string WindowTitle { get; } = "MremoteLP " + Number;

    private static string ShortCommit(string informational)
    {
        var plus = informational.IndexOf('+');
        if (plus < 0)
        {
            return string.Empty;
        }

        var sha = informational[(plus + 1)..];
        return sha.Length > 7 ? sha[..7] : sha;
    }
}
