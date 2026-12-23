using Yaar.Core.Review;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Where rule ids and pull request numbers lead (change add-reference-links, decision 134).</summary>
public sealed class ReferenceLinkTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    private async Task<MainViewModel> Main(bool reviewed)
    {
        _manager.WithReview();
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.6.0", installed: false), _manager.Shell, () => 0));
        await main.Picker.Loading;
        await ((BusyViewModel)main.Page).Loading;
        if (reviewed)
        {
            main.OpenRunReview(null, start: true);
            await main.Reviewing;
        }

        return main;
    }

    private static async Task Read(References references)
    {
        do
        {
            await references.Reading;
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
        while (!references.Reading.IsCompleted);
    }

    [Fact]
    public async Task Pull_request_with_a_review_opens_its_findings()
    {
        var main = await Main(reviewed: true);
        Assert.True(main.References.IsReviewed(42));
        await Read(main.References);

        Assert.True(main.References.IsReviewed(42));
        Assert.Equal("Findings of #42", main.References.PullRequestToolTip(42));
        main.References.OpenPullRequestCommand.Execute(42);
        await Assert.IsType<FindingQueueViewModel>(main.Page).Loading;
        Assert.Empty(_manager.Shell.Opened);
    }

    [Fact]
    public async Task Pull_request_whose_review_found_nothing_opens_in_yaar_too()
    {
        var main = await Main(reviewed: true);
        var workflow = main.Session().Workflow;
        ReviewStore.Save(workflow.Reviews, workflow.SavedReview(42)! with { Findings = [] });
        main.References.Refresh();
        main.References.IsReviewed(42);
        await Read(main.References);

        main.References.OpenPullRequestCommand.Execute(42);

        // There a missed problem is reported (decision 136).
        var queue = Assert.IsType<FindingQueueViewModel>(main.Page);
        await queue.Loading;
        Assert.True(queue.OpenMissedCommand.CanExecute(null));
    }

    [Fact]
    public async Task Pull_request_without_a_review_opens_the_browser()
    {
        var main = await Main(reviewed: false);
        var page = main.Page;
        var changed = 0;
        main.References.Changed += (_, _) => changed++;
        main.References.IsReviewed(42);
        await Read(main.References);

        Assert.True(changed > 0);
        Assert.False(main.References.IsReviewed(42));
        Assert.Equal("Not reviewed: opens #42 in the browser", main.References.PullRequestToolTip(42));
        main.References.OpenPullRequestCommand.Execute(42);
        Assert.Same(page, main.Page);
        Assert.EndsWith("/pullrequest/42", Assert.Single(_manager.Shell.Opened), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rule_opens_in_train_and_a_rule_that_is_gone_is_no_link()
    {
        var main = await Main(reviewed: false);
        Assert.True(main.References.IsRule("DEMO-001")); // not read yet: a link
        await Read(main.References);

        Assert.True(main.References.IsRule("DEMO-001"));
        Assert.False(main.References.IsRule("GONE-001"));
        Assert.Equal("Not in the rule folder any more", main.References.RuleToolTip("GONE-001"));
        Assert.False(main.References.OpenRuleCommand.CanExecute("GONE-001"));
        main.References.OpenRuleCommand.Execute("DEMO-001");
        Assert.Equal("DEMO-001", Assert.IsType<RuleDetailViewModel>(main.Page).RuleId);
        Assert.Equal("← To do", main.BackLabel);
    }

    [Fact]
    public void Lines_of_yaar_hold_links_for_known_ids_only()
    {
        var pieces = ReferenceText.Split("✓ Clean: #43 Fix #4711 · ○ DEMO-003 0 / 3, X-1", new HashSet<int> { 42, 43 }, id => id == "DEMO-003");

        Assert.Equal(new[] { "✓ Clean: ", "#43", " Fix #4711 · ○ ", "DEMO-003", " 0 / 3, X-1" }, pieces.Select(p => p.Text));
        Assert.Equal((43, "DEMO-003"), (pieces[1].PullRequest!.Value, pieces[3].RuleId!));
        Assert.Equal(3, pieces.Count(p => p.PullRequest is null && p.RuleId is null));
        Assert.Empty(ReferenceText.Split("", new HashSet<int>(), _ => true));
    }
}
