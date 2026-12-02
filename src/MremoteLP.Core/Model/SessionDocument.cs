using System.Security.Cryptography;

namespace MremoteLP.Core.Model;

public class SessionDocument
{
    public const int CurrentSchemaVersion = 2;
    public static readonly Guid RootId = new("00000000-0000-0000-0000-000000000001");

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public SecurityHeader Security { get; set; } = SecurityHeader.CreateDefault();
    public List<CredentialProfile> CredentialProfiles { get; set; } = [];
    public FolderNode Root { get; set; } = new() { Id = RootId, Name = "Connexions" };
    public List<KnownHostEntry> KnownHosts { get; set; } = [];
    public List<TrustedCertificateEntry> TrustedCertificates { get; set; } = [];

    public static SessionDocument CreateNew() => new();

    public void RebuildParents()
    {
        Root.Parent = null;
        Link(Root);

        static void Link(FolderNode folder)
        {
            foreach (var child in folder.Children)
            {
                child.Parent = folder;
                if (child is FolderNode sub)
                {
                    Link(sub);
                }
            }
        }
    }

    public TreeNode? FindNode(Guid id) => EnumerateNodes().FirstOrDefault(n => n.Id == id);

    public SessionNode? FindSession(Guid id) => EnumerateSessions().FirstOrDefault(n => n.Id == id);

    public CredentialProfile? FindProfile(Guid id) => CredentialProfiles.FirstOrDefault(p => p.Id == id);

    public IEnumerable<TreeNode> EnumerateNodes()
    {
        yield return Root;
        var stack = new Stack<FolderNode>();
        stack.Push(Root);
        while (stack.Count > 0)
        {
            var folder = stack.Pop();
            foreach (var child in folder.Children)
            {
                yield return child;
                if (child is FolderNode sub)
                {
                    stack.Push(sub);
                }
            }
        }
    }

    public IEnumerable<SessionNode> EnumerateSessions() => EnumerateNodes().OfType<SessionNode>();
}

public class SecurityHeader
{
    public const int DefaultIterations = 600_000;

    public ProtectionMode Mode { get; set; }
    public string Algorithm { get; set; } = "AES-256-GCM";
    public string Kdf { get; set; } = "PBKDF2-HMAC-SHA256";
    public int AlgorithmVersion { get; set; } = 1;
    public int Iterations { get; set; } = DefaultIterations;
    public string Salt { get; set; } = "";
    public string? Verifier { get; set; }

    public static SecurityHeader CreateDefault(int iterations = DefaultIterations) => new()
    {
        Mode = ProtectionMode.Default,
        Iterations = iterations,
        Salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)),
    };
}

public record KnownHostEntry(string Host, int Port, string Algorithm, string Fingerprint, DateTimeOffset FirstSeenUtc);

public record TrustedCertificateEntry(string Host, int Port, string Fingerprint, string? Subject, DateTimeOffset FirstSeenUtc);
