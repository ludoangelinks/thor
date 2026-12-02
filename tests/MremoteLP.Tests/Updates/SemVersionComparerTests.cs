using MremoteLP.Core.Updates;

namespace MremoteLP.Tests.Updates;

public class SemVersionComparerTests
{
    [Theory]
    [InlineData("v1.2.3", 1, 2, 3)]
    [InlineData("1.2.3", 1, 2, 3)]
    [InlineData("v1.2.3-rc.1", 1, 2, 3)]
    [InlineData("1.2.3+abc123", 1, 2, 3)]
    [InlineData("1.2.3-rc1+sha", 1, 2, 3)]
    [InlineData("2.0", 2, 0, 0)]
    public void TryParse_accepts_valid(string text, int major, int minor, int patch)
    {
        Assert.True(SemVersionComparer.TryParse(text, out var v));
        Assert.Equal(new Version(major, minor, patch), v);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("v")]
    [InlineData("1.x.3")]
    [InlineData("1..3")]
    public void TryParse_rejects_invalid(string? text)
    {
        Assert.False(SemVersionComparer.TryParse(text, out _));
    }

    [Fact]
    public void IsNewer_compares_numerically()
    {
        Assert.True(SemVersionComparer.IsNewer("1.10.0", "1.9.0"));
        Assert.True(SemVersionComparer.IsNewer("v2.0.0", "1.99.99"));
        Assert.False(SemVersionComparer.IsNewer("1.9.0", "1.10.0"));
    }

    [Fact]
    public void IsNewer_false_when_equal_or_invalid()
    {
        Assert.False(SemVersionComparer.IsNewer("1.2.3", "v1.2.3"));
        Assert.False(SemVersionComparer.IsNewer("1.2.3-rc", "1.2.3"));
        Assert.False(SemVersionComparer.IsNewer("zzz", "1.0.0"));
        Assert.False(SemVersionComparer.IsNewer("1.0.0", "zzz"));
    }
}
