using MremoteLP.Core.Updates;

namespace MremoteLP.Tests.Updates;

public class GitHubReleaseParserTests
{
    internal static string Json(
        string tag = "v1.2.3",
        bool draft = false,
        bool prerelease = false,
        string assetName = "MremoteLP.exe",
        string? digest = "sha256:ABCDEF0123") =>
        $$"""
        {
          "tag_name": "{{tag}}",
          "name": "Version 1.2.3",
          "body": "Notes",
          "html_url": "https://github.com/x/y/releases/tag/v1.2.3",
          "draft": {{(draft ? "true" : "false")}},
          "prerelease": {{(prerelease ? "true" : "false")}},
          "assets": [
            { "name": "other.zip", "browser_download_url": "https://dl/other.zip", "size": 1 },
            { "name": "{{assetName}}", "browser_download_url": "https://dl/MremoteLP.exe", "size": 1234,
              "digest": {{(digest is null ? "null" : "\"" + digest + "\"")}} }
          ]
        }
        """;

    [Fact]
    public void Parses_full_release()
    {
        var r = GitHubReleaseParser.Parse(Json());
        Assert.NotNull(r);
        Assert.Equal("v1.2.3", r.Tag);
        Assert.Equal(new Version(1, 2, 3), r.Version);
        Assert.Equal("Version 1.2.3", r.Name);
        Assert.Equal("Notes", r.Notes);
        Assert.Equal("https://github.com/x/y/releases/tag/v1.2.3", r.HtmlUrl);
        Assert.Equal("MremoteLP.exe", r.AssetName);
        Assert.Equal("https://dl/MremoteLP.exe", r.AssetUrl);
        Assert.Equal(1234, r.AssetSize);
        Assert.Equal("abcdef0123", r.Sha256Hex);
    }

    [Fact]
    public void Digest_absent_gives_null_hash()
    {
        Assert.Null(GitHubReleaseParser.Parse(Json(digest: null))!.Sha256Hex);
    }

    [Fact]
    public void Asset_name_is_case_insensitive()
    {
        Assert.NotNull(GitHubReleaseParser.Parse(Json(assetName: "mremotelp.EXE")));
    }

    [Fact]
    public void Missing_asset_gives_null()
    {
        Assert.Null(GitHubReleaseParser.Parse(Json(assetName: "nope.exe")));
    }

    [Fact]
    public void Thor_asset_is_found()
    {
        Assert.Equal("Thor.exe", GitHubReleaseParser.Parse(Json(assetName: "Thor.exe"))!.AssetName);
    }

    [Fact]
    public void Thor_asset_wins_over_legacy_name()
    {
        const string json = """
            { "tag_name": "v2.0.0", "assets": [
              { "name": "MremoteLP.exe", "browser_download_url": "https://dl/legacy", "size": 1 },
              { "name": "Thor.exe", "browser_download_url": "https://dl/thor", "size": 2 } ] }
            """;
        Assert.Equal("https://dl/thor", GitHubReleaseParser.Parse(json)!.AssetUrl);
    }

    [Fact]
    public void Draft_and_prerelease_give_null()
    {
        Assert.Null(GitHubReleaseParser.Parse(Json(draft: true)));
        Assert.Null(GitHubReleaseParser.Parse(Json(prerelease: true)));
    }

    [Fact]
    public void Invalid_tag_gives_null()
    {
        Assert.Null(GitHubReleaseParser.Parse(Json(tag: "latest")));
    }
}
