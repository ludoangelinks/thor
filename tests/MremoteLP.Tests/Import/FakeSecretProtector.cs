using System.Text;
using MremoteLP.Core.Security;

namespace MremoteLP.Tests.Import;

/// <summary>Protecteur factice : "enc:v1:" + base64(UTF-8 du clair). Réservé aux tests.</summary>
public sealed class FakeSecretProtector : ISecretProtector
{
    public bool IsUnlocked => true;

    public Task WhenReadyAsync(CancellationToken ct = default) => Task.CompletedTask;

    public string Protect(ReadOnlySpan<char> plaintext) =>
        SecretFormat.Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(plaintext.ToArray()));

    public SecretValue? Unprotect(string? protectedValue)
    {
        if (string.IsNullOrEmpty(protectedValue))
        {
            return null;
        }

        return new SecretValue(Convert.FromBase64String(protectedValue[SecretFormat.Prefix.Length..]));
    }

    public string Reveal(string? protectedValue)
    {
        using var value = Unprotect(protectedValue);
        return value?.Reveal() ?? string.Empty;
    }
}
