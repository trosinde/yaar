using System.Net;
using Microsoft.Extensions.Configuration;
using Yaar.Application;
using Yaar.Web.Services;

namespace Yaar.Web.Tests;

/// <summary>Which release counts and how a check ends (change add-web-update-notice, D1, D2).</summary>
public sealed class UpdateCheckTests : IDisposable
{
    private readonly string _data = Path.Join(Path.GetTempPath(), "yaar-update-tests", Guid.NewGuid().ToString("N"));

    public UpdateCheckTests() => Directory.CreateDirectory(_data);

    public void Dispose() => Directory.Delete(_data, recursive: true);

    [Theory]
    [InlineData("0.1.0-rc9", "0.1.0-rc13")]
    [InlineData("0.1.0-rc13", "0.1.0")]
    [InlineData("0.1.0", "0.1.1")]
    [InlineData("0.9.0", "0.10.0")]
    [InlineData("1.0.0-alpha", "1.0.0-alpha.1")]
    [InlineData("1.0.0-alpha.1", "1.0.0-alpha.beta")]
    [InlineData("1.0.0-beta.2", "1.0.0-beta.11")]
    [InlineData("1.0.0-rc.1", "1.0.0")]
    [InlineData("v0.1.0-rc13", "0.1.0-rc14+abc")]
    public void Versions_in_SemVer_order(string lower, string higher)
    {
        var a = SemanticVersion.Parse(lower)!;
        var b = SemanticVersion.Parse(higher)!;

        Assert.True(a.ComparePrecedence(b) < 0, $"{lower} < {higher}");
        Assert.True(b.ComparePrecedence(a) > 0, $"{higher} > {lower}");
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.0")]
    [InlineData("1.0.x")]
    [InlineData("1.0.0-")]
    public void No_version_is_no_version(string text) => Assert.Null(SemanticVersion.Parse(text));

    [Fact]
    public void Newest_skips_drafts_and_releases_without_web()
    {
        var releases = new[]
        {
            Release("v0.3.0", draft: true),
            Release("v0.2.5", web: false),
            Release("v0.2.0"),
            Release("v0.1.5"),
        };

        Assert.Equal("0.2.0", UpdateCheck.Newest(releases, "0.1.0")?.Version);
    }

    [Fact]
    public void Prereleases_only_for_a_prerelease()
    {
        var releases = new[] { Release("v0.3.0-rc1"), Release("v0.2.1") };

        Assert.Equal("0.3.0-rc1", UpdateCheck.Newest(releases, "0.1.0-rc13")?.Version);
        Assert.Equal("0.2.1", UpdateCheck.Newest(releases, "0.2.0")?.Version);
        Assert.Null(UpdateCheck.Newest([Release("v0.3.0-rc1")], "0.2.0"));
    }

    [Fact]
    public void Nothing_when_the_running_version_is_the_newest()
    {
        Assert.Null(UpdateCheck.Newest([Release("v0.1.0-rc13"), Release("v0.1.0-rc9")], "0.1.0-rc13"));
        Assert.False(UpdateCheck.IsNewer(new ReleaseInfo("0.1.0-rc13", "v0.1.0-rc13", null, ""), "0.1.0-rc13"));
    }

    [Fact]
    public async Task Check_reads_the_releases_of_GitHub()
    {
        using var notice = Notice(new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""[{"tag_name":"v99.0.0","draft":false,"published_at":"2026-12-21T08:00:00Z","html_url":"https://example.local/r","assets":[{"name":"yaar-web-99.0.0-compose.yml"}]}]"""),
        }));

        var state = await notice.CheckAsync(TestContext.Current.CancellationToken);

        Assert.False(state.Failed);
        Assert.NotNull(state.Checked);
        Assert.Equal("99.0.0", notice.Available?.Version);
        Assert.True(File.Exists(Path.Join(_data, "update.json")));
    }

    [Fact]
    public async Task HTTP_error_gives_could_not_check_and_keeps_the_last_result()
    {
        var fail = false;
        using var notice = Notice(new Handler(_ => fail
            ? new HttpResponseMessage(HttpStatusCode.Forbidden)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""[{"tag_name":"v99.0.0","assets":[{"name":"yaar-web-99.0.0-compose.yml"}]}]""") }));
        await notice.CheckAsync(TestContext.Current.CancellationToken);

        fail = true;
        var state = await notice.CheckAsync(TestContext.Current.CancellationToken);

        Assert.True(state.Failed);
        Assert.Equal("99.0.0", notice.Available?.Version);
    }

    [Fact]
    public async Task Timeout_gives_could_not_check()
    {
        using var notice = Notice(new Handler(_ => throw new TaskCanceledException("timeout")));

        var state = await notice.CheckAsync(TestContext.Current.CancellationToken);

        Assert.True(state.Failed);
        Assert.Null(notice.Available);
    }

    [Fact]
    public async Task Off_checks_nothing()
    {
        var asked = false;
        using var notice = Notice(new Handler(_ => { asked = true; return new HttpResponseMessage(HttpStatusCode.OK); }), enabled: false);

        await notice.CheckAsync(TestContext.Current.CancellationToken);

        Assert.False(notice.Enabled);
        Assert.False(asked);
    }

    private UpdateNotice Notice(HttpMessageHandler handler, bool enabled = true)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [UpdateCheck.SwitchVariable] = enabled ? null : "false" })
            .Build();
        return new UpdateNotice(configuration, new WebPaths(_data), TimeProvider.System, handler);
    }

    private static GitHubRelease Release(string tag, bool draft = false, bool web = true)
    {
        var release = new GitHubRelease { Tag = tag, Draft = draft };
        release.Assets.Add(new GitHubAsset { Name = "SHA256SUMS.txt" });
        if (web)
        {
            release.Assets.Add(new GitHubAsset { Name = $"yaar-web-{tag.TrimStart('v')}-compose.yml" });
        }

        return release;
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }
}
