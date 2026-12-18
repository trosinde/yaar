using System.Globalization;
using Yade.Core.Review;

namespace Yade.Core.Tests;

public sealed class ReviewOverviewTests
{
    private const string Url = "https://devops.example.local/tfs/C/Demo/_git/app";
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 15, 10, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, RuleStatus> Statuses = new(StringComparer.Ordinal)
    {
        ["DEMO-001"] = RuleStatus.Released,
        ["DEMO-002"] = RuleStatus.Released,
        ["DEMO-003"] = RuleStatus.Observe,
    };

    private static RuleRun Run(string rule, RuleOutcome outcome, int findings = 0) =>
        new(rule, outcome, findings, outcome == RuleOutcome.NotApplicable ? null : "model-a", 10, 1, 0.001m);

    private static ReviewFinding Finding(string rule, Severity severity, string message = "Problem.") =>
        new(1, rule, "Rule " + rule, "L2", severity, RuleStatus.Released, "src/A.cs", 3, message, null);

    private static ReviewResult Review(int id, string title, RuleRun[] runs, ReviewFinding[]? findings = null, string[]? errors = null) =>
        new(Url, id, title, "refs/heads/f", "source", "base", Url, null, runs.Select(r => r.RuleId).ToList(), [], errors ?? [],
            findings ?? [], 0.001m, runs, "Demo Author", "category code · observe + released");

    /// <summary>42 critical, 46 major, 41 clean, 45 no rule applies, 44 error.</summary>
    private static List<(int, ReviewResult?)> Sample() =>
    [
        (41, Review(41, "Fix login", [Run("DEMO-001", RuleOutcome.Checked), Run("DEMO-002", RuleOutcome.Checked), Run("DEMO-003", RuleOutcome.Checked)])),
        (42, Review(42, "Order worker", [Run("DEMO-001", RuleOutcome.Checked), Run("DEMO-002", RuleOutcome.Checked), Run("DEMO-003", RuleOutcome.Finding, 1)],
            [Finding("DEMO-003", Severity.Critical)])),
        (44, Review(44, "Parser", [Run("DEMO-001", RuleOutcome.Error), Run("DEMO-002", RuleOutcome.NotApplicable), Run("DEMO-003", RuleOutcome.NotApplicable)],
            errors: ["DEMO-001: timeout"])),
        (45, Review(45, "Bump", [Run("DEMO-001", RuleOutcome.NotApplicable), Run("DEMO-002", RuleOutcome.NotApplicable), Run("DEMO-003", RuleOutcome.NotApplicable)])),
        (46, Review(46, "Payment retry", [Run("DEMO-001", RuleOutcome.Finding, 1), Run("DEMO-002", RuleOutcome.Checked), Run("DEMO-003", RuleOutcome.NotApplicable)],
            [Finding("DEMO-001", Severity.Major)])),
    ];

    [Fact]
    public void Default_shows_only_what_needs_attention()
    {
        var (view, _) = ReviewOverview.Build("app", Sample(), Statuses, null, all: false, Now);

        Assert.Equal("Review overview · app · category code · observe + released · 5 pull requests · 3 rules · 0.005 USD · 2026-12-18 15:10", view.Header);
        Assert.Equal("2 pull requests with findings · 1 clean · 1 no rule applies · 1 error", view.Status);
        var table = Assert.Single(view.Tables);
        Assert.Equal(new[] { "", "PR", "Title", "Author", "DEMO-001", "DEMO-003 ᵒ", "Findings", "USD" }, table.Columns);
        Assert.Equal(new[] { "🔴", "#42", "Order worker", "Demo Author", "✓", "🔴 1", "🔴 1", "0.001" }, table.Rows[0]);
        Assert.Equal(new[] { "🟡", "#46", "Payment retry", "Demo Author", "🟡 1", "–", "🟡 1", "0.001" }, table.Rows[1]);
        Assert.Equal(new[] { "", "Hits", "", "", "1 / 3", "1 / 2", "2 in 2 of 5 PRs", "0.005" }, table.Rows[2]);
        Assert.Equal(new[]
        {
            "✓ Clean: #41 Fix login",
            "– No rule applies: #45 Bump",
            "× Error: #44 Parser – DEMO-001: timeout",
            "○ Rules without a hit: DEMO-002 0 / 3",
        }, view.Notes);
        Assert.EndsWith("· full matrix: --all", view.Legend, StringComparison.Ordinal);
    }

    [Fact]
    public void All_shows_every_pull_request_and_rule()
    {
        var (view, _) = ReviewOverview.Build("app", Sample(), Statuses, null, all: true, Now);

        Assert.Null(view.Status);
        var table = Assert.Single(view.Tables);
        Assert.Equal(new[] { "PR", "Title", "Author", "DEMO-001", "DEMO-002", "DEMO-003 ᵒ", "Findings", "USD" }, table.Columns);
        Assert.Equal(new[] { "#42", "#46", "#41", "#45", "#44", "Hits" }, table.Rows.Select(r => r[0]));
        Assert.Equal(new[] { "#41", "Fix login", "Demo Author", "✓", "✓", "✓", "clean", "0.001" }, table.Rows[2]);
        Assert.Equal(new[] { "#45", "Bump", "Demo Author", "–", "–", "–", "no rule applies", "0.001" }, table.Rows[3]);
        Assert.Equal(new[] { "#44", "Parser", "Demo Author", "×", "–", "–", "error: DEMO-001: timeout", "0.001" }, table.Rows[4]);
        Assert.Equal(new[] { "Hits", "", "", "1 / 3", "0 / 3", "1 / 2", "2 in 2 of 5 PRs", "0.005" }, table.Rows[5]);
        Assert.Empty(view.Notes);
    }

    [Fact]
    public void New_findings_and_pull_requests_are_marked_against_the_last_overview()
    {
        var reviews = Sample();
        var (_, first) = ReviewOverview.Build("app", reviews.Where(r => r.Item1 != 46).ToList(), Statuses, null, all: false, Now);
        reviews[1] = (42, reviews[1].Item2! with
        {
            Findings = [Finding("DEMO-003", Severity.Critical), Finding("DEMO-003", Severity.Critical, "Second problem.")],
        });

        var (view, second) = ReviewOverview.Build("app", reviews, Statuses, first, all: false, Now);

        var rows = Assert.Single(view.Tables).Rows;
        Assert.Equal("🔴 2 (+1 new)", rows[0][5]);
        Assert.Equal("Payment retry (new)", rows[1][2]);
        Assert.Equal("🟡 1 (+1 new)", rows[1][4]);
        Assert.Contains(46, second.PullRequests);
        Assert.Equal(3, second.Findings.Count);
    }

    [Fact]
    public void Without_a_last_overview_nothing_is_new()
    {
        var (view, _) = ReviewOverview.Build("app", Sample(), Statuses, null, all: false, Now);

        Assert.DoesNotContain(view.Tables.SelectMany(t => t.Rows).SelectMany(r => r), c => c.Contains("new", StringComparison.Ordinal));
    }

    [Fact]
    public void Many_rules_are_split_into_blocks_of_eight()
    {
        var ids = Enumerable.Range(1, 10).Select(i => string.Create(CultureInfo.InvariantCulture, $"R-{i:00}")).ToList();
        var review = Review(42, "Wide", [.. ids.Select(id => Run(id, RuleOutcome.Finding, 1))], [.. ids.Select(id => Finding(id, Severity.Minor))]);

        var (view, _) = ReviewOverview.Build("app", [(42, review)], new Dictionary<string, RuleStatus>(), null, all: false, Now);

        Assert.Equal(2, view.Tables.Count);
        Assert.Equal(12, view.Tables[0].Columns.Count);
        Assert.DoesNotContain("Findings", view.Tables[0].Columns);
        Assert.Equal(new[] { "", "PR", "Title", "Author", "R-09", "R-10", "Findings", "USD" }, view.Tables[1].Columns);
        Assert.Equal("⚪ 10", view.Tables[1].Rows[0][6]);
        Assert.Equal("1 / 1", view.Tables[1].Rows[1][4]);
    }

    [Fact]
    public void Pull_request_without_review_is_named()
    {
        var (view, snapshot) = ReviewOverview.Build("app", [.. Sample(), (47, null)], Statuses, null, all: false, Now);

        Assert.Contains("Not reviewed: #47", view.Notes);
        Assert.EndsWith("· 1 not reviewed", view.Status, StringComparison.Ordinal);
        Assert.DoesNotContain(47, snapshot.PullRequests);
    }

    [Fact]
    public void Review_saved_without_runs_is_read_from_skipped_errors_and_findings()
    {
        var review = new ReviewResult(Url, 42, "Old", "refs/heads/f", "s", "b", Url, null, ["DEMO-001", "DEMO-002", "DEMO-003"],
            ["DEMO-002 (no matching files)"], ["DEMO-003: timeout"], [Finding("DEMO-001", Severity.Major)], null);

        var (view, _) = ReviewOverview.Build("app", [(42, review)], Statuses, null, all: true, Now);

        var row = Assert.Single(view.Tables).Rows[0];
        Assert.Equal(new[] { "#42", "Old", "", "🟡 1", "–", "×", "🟡 1", "?" }, row);
        Assert.Contains("· ? USD ·", view.Header, StringComparison.Ordinal);
    }

    [Fact]
    public void Last_overview_is_kept_per_selection()
    {
        using var temp = new TempRoot();
        var snapshot = new OverviewSnapshot([42], ["42|DEMO-003|src/A.cs|Problem."]);

        OverviewStore.Save(temp.Root, Url, "category code · released", snapshot);

        Assert.Equal(snapshot.Findings, OverviewStore.Load(temp.Root, Url, "category code · released")!.Findings);
        Assert.Null(OverviewStore.Load(temp.Root, Url, "category docs · released"));
    }
}
