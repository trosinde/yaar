using Yade.Core;

namespace Yade.Application.Tests;

/// <summary>Rule discovery from review comments (change add-rule-discovery, decision 64) against a fake Azure DevOps
/// with invented reviewers.</summary>
public sealed class DiscoveryServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 8, 0, 0, TimeSpan.Zero);

    private readonly ReviewFixture _fixture = new();

    public DiscoveryServiceTests()
    {
        _fixture.Azure.Completed = true;
        _fixture.Azure.ReviewThreads = true;
        _fixture.Variables[DiscoveryService.FolderVariable] = Path.Join(_fixture.Root, "discovery");
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Scan_lists_the_reviewers_alphabetically_without_bots_yade_and_the_author()
    {
        var scan = new DiscoveryService(_fixture.Environment()).Reviewers(_fixture.Project, DiscoveryService.Start(Now), Now, cancel: TestContext.Current.CancellationToken);

        Assert.Equal(2, scan.PullRequests);
        Assert.Equal(new[] { "Ben Reviewer", "Zoe Reviewer" }, scan.Reviewers.Select(r => r.Name));
        Assert.Equal("ben@example.local", scan.Reviewers[0].Id);
    }

    [Fact]
    public void Chosen_reviewers_are_kept_in_yade_json()
    {
        DiscoveryService.SaveChosen(_fixture.Rules, [new DiscoveryReviewer("Zoe Reviewer", "zoe@example.local"), new DiscoveryReviewer("Ben Reviewer", "ben@example.local")]);

        var chosen = DiscoveryService.Chosen(_fixture.Rules);

        Assert.Equal(new[] { "ben@example.local", "zoe@example.local" }, chosen.Select(r => r.Id));
        Assert.Equal(3, RuleConfigFile.Load(_fixture.Rules).Discovery.MinComments);
        Assert.Contains("\"discovery\"", File.ReadAllText(RuleConfigFile.PathOf(_fixture.Rules)), StringComparison.Ordinal);
    }

    [Fact]
    public void Collect_keeps_only_the_chosen_people_locally_and_without_names()
    {
        var discovery = new DiscoveryService(_fixture.Environment());
        Assert.Throws<InvalidOperationException>(() => discovery.Collect(_fixture.Project, DiscoveryService.Start(Now), Now, null, sinceLast: false, cancel: TestContext.Current.CancellationToken));

        DiscoveryService.SaveChosen(_fixture.Rules, [new DiscoveryReviewer("Ben Reviewer", "ben@example.local")]);
        var result = discovery.Collect(_fixture.Project, DiscoveryService.Start(Now), Now, null, sinceLast: false, cancel: TestContext.Current.CancellationToken);

        Assert.Equal(2, result.PullRequests);
        Assert.Equal(2, result.Kept);
        Assert.StartsWith(Path.Join(_fixture.Root, "discovery"), result.File, StringComparison.Ordinal);
        var text = File.ReadAllText(result.File);
        Assert.Contains("Bitte keine leeren catch-Blöcke", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Ben", text, StringComparison.Ordinal);
        Assert.DoesNotContain("example.local", text, StringComparison.Ordinal);
        Assert.True(result.Tokens > 0);

        var again = discovery.Collect(_fixture.Project, DiscoveryService.Start(Now), Now, null, sinceLast: true, cancel: TestContext.Current.CancellationToken);
        Assert.Equal(0, again.New);
        Assert.Equal(2, again.Kept);

        var zoe = discovery.Collect(_fixture.Project, DiscoveryService.Start(Now), Now, [new DiscoveryReviewer("zoe@example.local", "zoe@example.local")], sinceLast: false, cancel: TestContext.Current.CancellationToken);
        Assert.Equal(2, zoe.Kept);
        Assert.Contains("swallows the exception", File.ReadAllText(zoe.File), StringComparison.Ordinal);
    }
}
