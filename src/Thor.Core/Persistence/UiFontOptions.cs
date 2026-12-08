namespace Thor.Core.Persistence;

/// <summary>Polices et tailles proposées pour l'interface de l'application (le terminal a ses propres réglages).</summary>
public static class UiFontOptions
{
    public const string DefaultFamily = "Segoe UI";
    public const double DefaultSize = 12;

    public static IReadOnlyList<string> Families { get; } =
    [
        "Segoe UI", "Segoe UI Variable Text", "Calibri", "Tahoma", "Verdana", "Arial",
        "Bahnschrift", "Microsoft Sans Serif", "Trebuchet MS", "Corbel", "Candara",
    ];

    public static IReadOnlyList<double> Sizes { get; } = [11, 12, 13, 14, 15, 16];

    /// <summary>Retourne la police de la liste (insensible à la casse), sinon la police par défaut.</summary>
    public static string NormalizeFamily(string? family) =>
        Families.FirstOrDefault(f => string.Equals(f, family?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? DefaultFamily;

    /// <summary>Retourne la taille si elle figure dans la liste, sinon la taille par défaut.</summary>
    public static double NormalizeSize(double size) =>
        Sizes.Contains(size) ? size : DefaultSize;
}
