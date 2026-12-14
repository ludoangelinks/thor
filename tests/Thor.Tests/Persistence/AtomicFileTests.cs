using Thor.Core.Persistence;
using Xunit;

namespace Thor.Tests.Persistence;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "thor-atomic-" + Guid.NewGuid().ToString("N"));

    public AtomicFileTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task Replaces_target_once_a_brief_lock_is_released()
    {
        var path = Path.Combine(_dir, "settings.json");
        await File.WriteAllTextAsync(path, "ancien");

        var locker = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var release = Task.Run(async () =>
        {
            await Task.Delay(300);
            await locker.DisposeAsync();
        });

        await AtomicFile.WriteAllBytesAsync(path, "nouveau"u8.ToArray());
        await release;

        Assert.Equal("nouveau", await File.ReadAllTextAsync(path));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public async Task Keeps_target_and_cleans_temp_when_lock_persists()
    {
        var path = Path.Combine(_dir, "settings.json");
        await File.WriteAllTextAsync(path, "ancien");

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAnyAsync<IOException>(() => AtomicFile.WriteAllBytesAsync(path, "nouveau"u8.ToArray()));
        }

        Assert.Equal("ancien", await File.ReadAllTextAsync(path));
        Assert.Single(Directory.GetFiles(_dir));
    }
}
