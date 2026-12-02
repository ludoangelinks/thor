namespace MremoteLP.Core.Updates;

public sealed class UpdateException : Exception
{
    public UpdateException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

public sealed record ReleaseInfo(
    string Tag,
    Version Version,
    string Name,
    string Notes,
    string HtmlUrl,
    string AssetName,
    string AssetUrl,
    long AssetSize,
    string? Sha256Hex);
