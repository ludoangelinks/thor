using Thor.Core.Model;
using Thor.Core.Persistence;

namespace Thor.Tests.Persistence;

public sealed class FavoriteTests
{
    private static (SessionDocument Doc, FolderNode Client, SessionNode Inside, SessionNode Outside) Build()
    {
        var doc = new SessionDocument();
        var client = new FolderNode { Name = "Decotec" };
        var site = new FolderNode { Name = "Lyon" };
        var inside = new SessionNode { Name = "fil003", Host = "10.0.0.3" };
        var outside = new SessionNode { Name = "bastion", Host = "10.0.0.9" };
        SessionTreeOperations.Add(doc.Root, client);
        SessionTreeOperations.Add(client, site);
        SessionTreeOperations.Add(site, inside);
        SessionTreeOperations.Add(doc.Root, outside);
        return (doc, client, inside, outside);
    }

    [Fact]
    public void FavoriteFolder_IsListedAndPutsItsSessionsInFavoriteSearch()
    {
        var (doc, client, inside, outside) = Build();
        client.IsFavorite = true;

        Assert.Equal([client], SessionTreeOperations.FavoriteFolders(doc, ""));
        Assert.True(SessionTreeOperations.IsInFavorites(inside));
        Assert.False(SessionTreeOperations.IsInFavorites(outside));
        Assert.Equal([inside], SessionTreeOperations.Search(doc, "10.0", favoritesOnly: true));
    }

    [Fact]
    public void FavoriteFolders_FilteredByQuery()
    {
        var (doc, client, _, _) = Build();
        client.IsFavorite = true;

        Assert.Single(SessionTreeOperations.FavoriteFolders(doc, "deco"));
        Assert.Empty(SessionTreeOperations.FavoriteFolders(doc, "autre"));
    }

    [Fact]
    public void FolderFavorite_SurvivesJsonRoundTrip()
    {
        var (doc, client, _, _) = Build();
        client.IsFavorite = true;

        var reloaded = SessionJson.Deserialize(SessionJson.Serialize(doc));

        var folder = Assert.IsType<FolderNode>(reloaded.Root.Children[0]);
        Assert.True(folder.IsFavorite);
        Assert.False(reloaded.Root.Children[1].IsFavorite);
    }
}
