using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;
using MremoteLP.Tests.Support;

namespace MremoteLP.Tests.Persistence;

public class JsonSessionStoreTests
{
    [Fact]
    public async Task Save_KeepsTenBackups()
    {
        using var fx = await StoreFixture.CreateAsync();
        for (var i = 0; i < 15; i++)
        {
            fx.Store.Document.Root.Name = $"Racine {i}";
            Assert.Equal(SaveResult.Saved, await fx.Store.SaveAsync());
        }

        var backups = fx.Store.ListBackups();
        Assert.Equal(10, backups.Count);
        Assert.Equal(backups.OrderByDescending(Path.GetFileName).ToList(), backups);
        Assert.Equal(10, Directory.GetFiles(fx.Dir.Combine("backups")).Length);
    }

    [Fact]
    public async Task Save_ExternalModification_ReturnsConflict()
    {
        using var fx = await StoreFixture.CreateAsync();
        var external = File.ReadAllText(fx.SessionsFile) + "\n";
        File.WriteAllText(fx.SessionsFile, external);
        fx.Store.Document.Root.Name = "Modif locale";

        var result = await fx.Store.SaveAsync();

        Assert.Equal(SaveResult.Conflict, result);
        Assert.Equal(external, File.ReadAllText(fx.SessionsFile));
        Assert.Equal("Modif locale", fx.Store.Document.Root.Name);
    }

    [Fact]
    public async Task Save_Force_Overwrites()
    {
        using var fx = await StoreFixture.CreateAsync();
        File.AppendAllText(fx.SessionsFile, "\n");
        fx.Store.Document.Root.Name = "Modif locale";

        Assert.Equal(SaveResult.Conflict, await fx.Store.SaveAsync());
        Assert.Equal(SaveResult.Saved, await fx.Store.SaveAsync(force: true));
        Assert.Contains("Modif locale", File.ReadAllText(fx.SessionsFile));
        Assert.Equal(SaveResult.Saved, await fx.Store.SaveAsync());

        await fx.Store.ReloadAsync();
        Assert.Equal("Modif locale", fx.Store.Document.Root.Name);
    }

    [Fact]
    public async Task Save_Atomic_NoTempFileLeft()
    {
        using var fx = await StoreFixture.CreateAsync();
        for (var i = 0; i < 3; i++)
        {
            fx.Store.Document.Root.Name = $"R{i}";
            await fx.Store.SaveAsync();
        }

        var files = Directory.GetFiles(fx.Dir.Path).Select(Path.GetFileName).ToList();
        Assert.DoesNotContain(files, f => f!.EndsWith(".tmp", StringComparison.Ordinal));
        Assert.Contains("sessions.json", files);
        Assert.Equal(["sessions.json"], files.Where(f => f!.StartsWith('.') || f.EndsWith(".json")).ToList());
    }

    [Fact]
    public async Task Duplicate_And_Move_KeepParentsConsistent()
    {
        using var fx = await StoreFixture.CreateAsync();
        var doc = fx.Store.Document;
        var clients = (FolderNode)doc.FindNode(TestDocuments.ClientsId)!;
        var web = doc.FindSession(TestDocuments.WebId)!;

        var copy = SessionTreeOperations.DuplicateSession(web);
        Assert.Equal("srv-web-01 (copie)", copy.Name);
        Assert.NotEqual(web.Id, copy.Id);
        Assert.False(copy.IsFavorite);
        Assert.Equal(clients.Children.IndexOf(web) + 1, clients.Children.IndexOf(copy));
        Assert.NotEqual(web.Tunnels[0].Id, copy.Tunnels[0].Id);
        Assert.Equal(web.Tunnels[0].BindPort, copy.Tunnels[0].BindPort);
        Assert.Equal(web.Settings.JumpHostChain, copy.Settings.JumpHostChain);
        Assert.NotSame(web.Settings.JumpHostChain, copy.Settings.JumpHostChain);

        var sub = new FolderNode { Name = "Sous-dossier" };
        SessionTreeOperations.Add(clients, sub);
        Assert.False(SessionTreeOperations.CanMove(clients, sub));
        Assert.False(SessionTreeOperations.CanMove(doc.Root, clients));
        Assert.Throws<InvalidOperationException>(() => SessionTreeOperations.Move(clients, sub, 0));
        SessionTreeOperations.Move(copy, sub, 0);
        SessionTreeOperations.Move(doc.FindSession(TestDocuments.RdpId)!, clients, 0);
        Assert.Same(sub, copy.Parent);
        Assert.Same(clients, doc.FindSession(TestDocuments.RdpId)!.Parent);
        Assert.Equal(TestDocuments.RdpId, clients.Children[0].Id);

        SessionTreeOperations.Remove(doc.FindSession(TestDocuments.EsxiId)!);
        Assert.Null(doc.FindSession(TestDocuments.EsxiId));

        Assert.Equal(SaveResult.Saved, await fx.Store.SaveAsync());
        await fx.Store.ReloadAsync();
        foreach (var node in fx.Store.Document.EnumerateNodes().Where(n => n != fx.Store.Document.Root))
        {
            Assert.NotNull(node.Parent);
            Assert.Contains(node, node.Parent!.Children);
        }

        Assert.Equal(sub.Id, fx.Store.Document.FindSession(copy.Id)!.Parent!.Id);

        Assert.Single(SessionTreeOperations.Search(fx.Store.Document, "BASTION"));
        Assert.Equal(2, SessionTreeOperations.Search(fx.Store.Document, "preproduction").Count);
        Assert.Equal(2, SessionTreeOperations.Search(fx.Store.Document, "web").Count);
        Assert.Single(SessionTreeOperations.Search(fx.Store.Document, "web", favoritesOnly: true));
    }
}
