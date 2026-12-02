using Thor.Core.Model;
using Thor.Core.Persistence;
using Thor.Tests.Support;

namespace Thor.Tests.Persistence;

public class SessionSearchTests
{
    [Fact]
    public void Search_FolderName_FindsSessionsInsideIt()
    {
        var doc = TestDocuments.CreateSample();

        var found = SessionTreeOperations.Search(doc, "CLIENTS");

        Assert.Equal(["bastion", "srv-web-01"], found.Select(s => s.Name).Order().ToArray());
    }

    [Fact]
    public void Search_FolderAndSessionTerms_MustAllMatch()
    {
        var doc = TestDocuments.CreateSample();
        var nested = new FolderNode { Name = "Décotec" };
        nested.Children.Add(new SessionNode { Name = "FTZCV2SRVFIL003", Host = "172.28.147.230" });
        doc.Root.Children.Add(nested);
        doc.RebuildParents();

        Assert.Equal("FTZCV2SRVFIL003", Assert.Single(SessionTreeOperations.Search(doc, "decotec")).Name);
        Assert.Single(SessionTreeOperations.Search(doc, "decotec fil003"));
        Assert.Empty(SessionTreeOperations.Search(doc, "decotec bastion"));
    }
}
