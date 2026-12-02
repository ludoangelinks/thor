using System.Net;
using System.Security.Cryptography;
using MremoteLP.Core.Updates;

namespace MremoteLP.Tests.Updates;

public sealed class UpdateInstallerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mremotelp-upd-" + Guid.NewGuid().ToString("N"));
    private readonly string _exe;
    private static readonly byte[] Payload = Enumerable.Range(0, 5000).Select(i => (byte)(i % 251)).ToArray();

    public UpdateInstallerTests()
    {
        Directory.CreateDirectory(_dir);
        _exe = Path.Combine(_dir, "MremoteLP.exe");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
        }
    }

    private static ReleaseInfo Release(long size, string? sha) =>
        new("v2.0.0", new Version(2, 0, 0), "n", "b", "h", "MremoteLP.exe", "https://dl/MremoteLP.exe", size, sha);

    private static HttpClient Client() =>
        new(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Payload) }));

    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    [Fact]
    public async Task Download_ok_with_hash_and_progress()
    {
        var inst = new UpdateInstaller(_exe);
        double last = 0;
        await inst.DownloadAsync(Client(), Release(Payload.Length, Hash(Payload)), new Progress<double>(p => last = p), default);
        Assert.Equal(Payload, File.ReadAllBytes(inst.NewPath));
        await Task.Delay(50);
        Assert.True(last <= 1.0);
    }

    [Fact]
    public async Task Download_ok_without_hash()
    {
        var inst = new UpdateInstaller(_exe);
        await inst.DownloadAsync(Client(), Release(Payload.Length, null), null, default);
        Assert.True(File.Exists(inst.NewPath));
    }

    [Fact]
    public async Task Download_bad_hash_deletes_new()
    {
        var inst = new UpdateInstaller(_exe);
        await Assert.ThrowsAsync<UpdateException>(() =>
            inst.DownloadAsync(Client(), Release(Payload.Length, new string('0', 64)), null, default));
        Assert.False(File.Exists(inst.NewPath));
    }

    [Fact]
    public async Task Download_bad_size_deletes_new()
    {
        var inst = new UpdateInstaller(_exe);
        await Assert.ThrowsAsync<UpdateException>(() =>
            inst.DownloadAsync(Client(), Release(Payload.Length + 1, null), null, default));
        Assert.False(File.Exists(inst.NewPath));
    }

    [Fact]
    public async Task Download_cancelled_propagates_and_deletes_new()
    {
        var inst = new UpdateInstaller(_exe);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            inst.DownloadAsync(Client(), Release(Payload.Length, null), null, cts.Token));
        Assert.False(File.Exists(inst.NewPath));
    }

    [Fact]
    public void Swap_moves_exe_to_old_and_new_to_exe()
    {
        File.WriteAllText(_exe, "old");
        var inst = new UpdateInstaller(_exe);
        File.WriteAllText(inst.NewPath, "new");
        File.WriteAllText(inst.OldPath, "stale");

        inst.Swap();

        Assert.Equal("new", File.ReadAllText(_exe));
        Assert.Equal("old", File.ReadAllText(inst.OldPath));
        Assert.False(File.Exists(inst.NewPath));
    }

    [Fact]
    public void Swap_restores_when_new_missing()
    {
        File.WriteAllText(_exe, "old");
        var inst = new UpdateInstaller(_exe);

        Assert.Throws<UpdateException>(() => inst.Swap());

        Assert.Equal("old", File.ReadAllText(_exe));
    }

    [Fact]
    public void CleanupOld_removes_both_and_tolerates_absence()
    {
        var inst = new UpdateInstaller(_exe);
        File.WriteAllText(inst.NewPath, "n");
        File.WriteAllText(inst.OldPath, "o");
        UpdateInstaller.CleanupOld(_exe);
        Assert.False(File.Exists(inst.NewPath));
        Assert.False(File.Exists(inst.OldPath));
        UpdateInstaller.CleanupOld(_exe);
    }

    [Fact]
    public void CanWriteDirectory_true_for_temp_false_for_missing()
    {
        Assert.True(new UpdateInstaller(_exe).CanWriteDirectory());
        Assert.False(new UpdateInstaller(Path.Combine(_dir, "nope", "x.exe")).CanWriteDirectory());
    }
}
