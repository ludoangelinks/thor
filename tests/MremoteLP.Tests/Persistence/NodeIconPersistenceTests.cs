using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;

namespace MremoteLP.Tests.Persistence;

public class NodeIconPersistenceTests
{
    private static (SessionDocument Doc, FolderNode Folder, SessionNode Session) Build(string? sessionIcon, string? folderIcon)
    {
        var doc = new SessionDocument();
        var folder = new FolderNode { Name = "Dossier", Icon = folderIcon, Parent = doc.Root };
        var session = new SessionNode { Name = "Srv", Host = "h", Protocol = ProtocolKind.Ssh, Icon = sessionIcon, Parent = folder };
        folder.Children.Add(session);
        doc.Root.Children.Add(folder);
        return (doc, folder, session);
    }

    [Fact]
    public void RoundTrip_PreservesIcon_OnSessionAndFolder()
    {
        var (doc, folder, session) = Build("server-linux", "building");

        var loaded = SessionJson.Deserialize(SessionJson.Serialize(doc));

        Assert.Equal("server-linux", loaded.FindSession(session.Id)!.Icon);
        var f = loaded.EnumerateNodes().OfType<FolderNode>().Single(x => x.Id == folder.Id);
        Assert.Equal("building", f.Icon);
    }

    [Fact]
    public void Deserialize_V2WithoutIconField_IconIsNull()
    {
        const string json = """
        {
          "schemaVersion": 2,
          "root": {
            "type": "folder",
            "id": "00000000-0000-0000-0000-000000000001",
            "name": "Connexions",
            "children": [
              { "type": "session", "id": "11111111-1111-1111-1111-111111111111", "name": "Srv", "host": "h", "protocol": "ssh" }
            ]
          }
        }
        """;

        var doc = SessionJson.Deserialize(json);

        Assert.Null(doc.Root.Icon);
        Assert.Null(doc.EnumerateSessions().Single().Icon);
    }

    [Fact]
    public void Serialize_NullIcon_OmitsIconKey()
    {
        var (doc, _, _) = Build(null, null);

        Assert.DoesNotContain("\"icon\"", SessionJson.Serialize(doc));
    }

    [Fact]
    public void Serialize_UnknownIcon_IsPreserved()
    {
        var (doc, folder, session) = Build("icone-inconnue-xyz", "autre-inconnue");

        var json = SessionJson.Serialize(doc);
        Assert.Contains("\"icon\": \"icone-inconnue-xyz\"", json);
        var loaded = SessionJson.Deserialize(json);

        Assert.Equal("icone-inconnue-xyz", loaded.FindSession(session.Id)!.Icon);
        Assert.Equal("autre-inconnue", loaded.EnumerateNodes().OfType<FolderNode>().Single(x => x.Id == folder.Id).Icon);
    }

    [Fact]
    public void DuplicateSession_CopiesIcon()
    {
        var (_, _, session) = Build("server-linux", null);

        var copy = SessionTreeOperations.DuplicateSession(session);

        Assert.Equal("server-linux", copy.Icon);
    }
}
