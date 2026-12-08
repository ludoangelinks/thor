using System.Text.Json;
using Thor.Core.Persistence;

namespace Thor.Tests.Persistence;

public class UiFontOptionsTests
{
    [Theory]
    [InlineData("calibri", "Calibri")]
    [InlineData("  Tahoma ", "Tahoma")]
    [InlineData("Comic Sans MS", "Segoe UI")]
    [InlineData(null, "Segoe UI")]
    [InlineData("", "Segoe UI")]
    public void NormalizeFamily_MatchesListOrFallsBack(string? input, string expected) =>
        Assert.Equal(expected, UiFontOptions.NormalizeFamily(input));

    [Theory]
    [InlineData(11, 11)]
    [InlineData(16, 16)]
    [InlineData(12.5, 12)]
    [InlineData(0, 12)]
    [InlineData(40, 12)]
    public void NormalizeSize_KeepsListedValuesOnly(double input, double expected) =>
        Assert.Equal(expected, UiFontOptions.NormalizeSize(input));

    [Fact]
    public void Defaults_AreInLists()
    {
        Assert.Contains(UiFontOptions.DefaultFamily, UiFontOptions.Families);
        Assert.Contains(UiFontOptions.DefaultSize, UiFontOptions.Sizes);
    }

    [Fact]
    public void OldSettingsJson_WithoutFontFields_UsesDefaults()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var settings = JsonSerializer.Deserialize<AppSettings>("{\"schemaVersion\":1,\"terminalFontSize\":16}", options)!;

        Assert.Equal(UiFontOptions.DefaultFamily, settings.UiFontFamily);
        Assert.Equal(UiFontOptions.DefaultSize, settings.UiFontSize);
        Assert.Equal(16, settings.TerminalFontSize);
    }
}
