using System.Net;
using System.Text;
using MremoteLP.Core.Updates;

namespace MremoteLP.Tests.Updates;

internal sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(respond(request));
    }
}

public class GitHubReleaseClientTests
{
    private static HttpResponseMessage Text(HttpStatusCode code, string body) =>
        new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Sends_expected_request_and_parses()
    {
        var handler = new FakeHandler(_ => Text(HttpStatusCode.OK, GitHubReleaseParserTests.Json()));
        var client = new GitHubReleaseClient(new HttpClient(handler));

        var r = await client.GetLatestAsync();

        Assert.NotNull(r);
        var req = Assert.Single(handler.Requests);
        Assert.Equal("https://api.github.com/repos/ludoangelinks/thor/releases/latest", req.RequestUri!.ToString());
        Assert.Contains("MremoteLP-Updater", req.Headers.GetValues("User-Agent"));
        Assert.Contains("application/vnd.github+json", req.Headers.GetValues("Accept"));
        Assert.Contains("2022-11-28", req.Headers.GetValues("X-GitHub-Api-Version"));
    }

    [Fact]
    public async Task NotFound_gives_null()
    {
        var client = new GitHubReleaseClient(new HttpClient(new FakeHandler(_ => Text(HttpStatusCode.NotFound, "{}"))));
        Assert.Null(await client.GetLatestAsync());
    }

    [Fact]
    public async Task Forbidden_throws_UpdateException()
    {
        var client = new GitHubReleaseClient(new HttpClient(new FakeHandler(_ => Text(HttpStatusCode.Forbidden, "{}"))));
        await Assert.ThrowsAsync<UpdateException>(() => client.GetLatestAsync());
    }

    [Fact]
    public async Task ServerError_and_invalid_json_throw_UpdateException()
    {
        var c1 = new GitHubReleaseClient(new HttpClient(new FakeHandler(_ => Text(HttpStatusCode.InternalServerError, "{}"))));
        await Assert.ThrowsAsync<UpdateException>(() => c1.GetLatestAsync());
        var c2 = new GitHubReleaseClient(new HttpClient(new FakeHandler(_ => Text(HttpStatusCode.OK, "not json"))));
        await Assert.ThrowsAsync<UpdateException>(() => c2.GetLatestAsync());
    }
}
