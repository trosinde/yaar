using System.Globalization;
using Yaar.Core.Review;

namespace Yaar.Core.Tests;

public sealed class ReviewOverviewTests
{
    private const string Url = "https://devops.example.local/tfs/C/Demo/_git/app";
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 15, 10, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, OverviewRule> Rules = new(StringComparer.Ordinal)
    {
        ["DEMO-001"] = new("Rule one", "code", RuleStatus.Released),
        ["DEMO-002"] = new("Rule two", "code", RuleStatus.Released),
        ["DEMO-003"] = new("Rule three", "code", RuleStatus.Observe),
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
        var (view, _) = ReviewOverview.Build("app", Sample(), Rules, null, all: false, Now);

        Assert.Equal("Review overview · app · category code · observe + released · 5 pull requests · 3 rules · 0.005 USD · 2026-12-18 15:10", view.Header);
        Assert.Equal("2 pull requests with findings · 1 clean · 1 no rule applies · 1 error", view.Status);
        var table = Assert.Single(view.Tables);
        Assert.Equal("code · 3 rules · 2 findings in 2 pull requests", table.Title);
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
        var (view, _) = ReviewOverview.Build("app", Sample(), Rules, null, all: true, Now);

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
        var (_, first) = ReviewOverview.Build("app", reviews.Where(r => r.Item1 != 46).ToList(), Rules, null, all: false, Now);
        reviews[1] = (42, reviews[1].Item2! with
        {
            Findings = [Finding("DEMO-003", Severity.Critical), Finding("DEMO-003", Severity.Critical, "Second problem.")],
        });

        var (view, second) = ReviewOverview.Build("app", reviews, Rules, first, all: false, Now);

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
        var (view, _) = ReviewOverview.Build("app", Sample(), Rules, null, all: false, Now);

        Assert.DoesNotContain(view.Tables.SelectMany(t => t.Rows).SelectMany(r => r), c => c.Contains("new", StringComparison.Ordinal));
    }

    [Fact]
    public void Each_category_gets_its_own_table()
    {
        var rules = new Dictionary<string, OverviewRule>(Rules, StringComparer.Ordinal) { ["DEMO-003"] = new("Rule three", "resources", RuleStatus.Observe) };

        var (view, _) = ReviewOverview.Build("app", Sample(), rules, null, all: false, Now);

        Assert.Equal(new[] { "code · 2 rules · 1 finding in 1 pull request", "resources · 1 rule · 1 finding in 1 pull request" }, view.Tables.Select(t => t.Title));
        Assert.Equal(new[] { "", "PR", "Title", "Author", "DEMO-001", "Findings", "USD" }, view.Tables[0].Columns);
        Assert.Equal(new[] { "🟡", "#46", "Payment retry", "Demo Author", "🟡 1", "🟡 1", "0.002" }, view.Tables[0].Rows[0]);
        Assert.Equal(new[] { "🔴", "#42", "Order worker", "Demo Author", "🔴 1", "🔴 1", "0.001" }, view.Tables[1].Rows[0]);
        Assert.Equal("2 pull requests with findings · 1 clean · 1 no rule applies · 1 error", view.Status);
        Assert.Contains("○ Rules without a hit: DEMO-002 0 / 3", view.Notes);
    }

    [Fact]
    public void Rule_that_is_gone_is_listed_in_the_last_category()
    {
        var rules = new Dictionary<string, OverviewRule>(StringComparer.Ordinal) { ["DEMO-003"] = Rules["DEMO-003"] with { Category = "resources" } };

        var (view, _) = ReviewOverview.Build("app", Sample(), rules, null, all: false, Now);

        Assert.StartsWith("resources ", view.Tables[0].Title, StringComparison.Ordinal);
        Assert.StartsWith("other ", view.Tables[1].Title, StringComparison.Ordinal);
    }

    /// <summary>Ten rules with a hit: API-01 major with three findings, API-02 major with one, the others minor.</summary>
    private static List<(int, ReviewResult?)> Wide(out Dictionary<string, OverviewRule> rules)
    {
        var ids = Enumerable.Range(1, 10).Select(i => string.Create(CultureInfo.InvariantCulture, $"API-{i:00}")).ToList();
        rules = ids.ToDictionary(id => id, id => new OverviewRule("Rule " + id, "api", id == "API-02" ? RuleStatus.Observe : RuleStatus.Released), StringComparer.Ordinal);
        ReviewFinding[] findings =
        [
            Finding("API-01", Severity.Major, "One."), Finding("API-01", Severity.Major, "Two."), Finding("API-01", Severity.Major, "Three."),
            Finding("API-02", Severity.Major), .. ids.Skip(2).Select(id => Finding(id, Severity.Minor)),
        ];
        return
        [
            (41, Review(41, "Small", [.. ids.Select(id => Run(id, id == "API-03" ? RuleOutcome.Finding : RuleOutcome.Checked))], [Finding("API-03", Severity.Minor)])),
            (42, Review(42, "Wide", [.. ids.Select(id => Run(id, RuleOutcome.Finding, 1))], findings)),
        ];
    }

    [Fact]
    public void Many_rules_give_a_narrow_table_with_the_rules_named()
    {
        var reviews = Wide(out var rules);

        var (view, _) = ReviewOverview.Build("app", reviews, rules, null, all: false, Now);

        var table = Assert.Single(view.Tables);
        Assert.Equal(new[] { "", "PR", "Title", "Author", "Findings", "Rules (API-…)" }, table.Columns);
        Assert.Equal(new[] { "🟡", "#42", "Wide", "Demo Author", "🟡 4 · ⚪ 8", "🟡 01 ×3, 02 ×1 · ⚪ 8 rules" }, table.Rows[0]);
        Assert.Equal(new[] { "⚪", "#41", "Small", "Demo Author", "⚪ 1", "⚪ 03 ×1" }, table.Rows[1]);
        Assert.Equal(2, table.Rows.Count);
        Assert.StartsWith("Hits: 01 1 / 2 · 02 ᵒ 1 / 2 · 03 2 / 2 · ", table.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void Narrow_table_names_four_rules_and_counts_the_rest()
    {
        var reviews = Wide(out var rules);
        var ids = rules.Keys.ToList();
        reviews[1] = (42, reviews[1].Item2! with { Findings = [.. ids.Select(id => Finding(id, Severity.Critical))], Errors = ["API-01: timeout"] });

        var (view, _) = ReviewOverview.Build("app", reviews, rules, null, all: false, Now);

        Assert.Equal("🔴 01 ×1, 02 ×1, 03 ×1, 04 ×1, +6 more", Assert.Single(view.Tables).Rows[0][5]);
        Assert.Contains("× Error: #42 Wide – API-01: timeout", view.Notes);
    }

    [Fact]
    public void Full_matrix_of_many_rules_is_split_into_blocks_of_eight()
    {
        var reviews = Wide(out var rules);

        var (view, _) = ReviewOverview.Build("app", reviews, rules, null, all: true, Now);

        Assert.Equal(2, view.Tables.Count);
        Assert.Equal(11, view.Tables[0].Columns.Count);
        Assert.DoesNotContain("Findings", view.Tables[0].Columns);
        Assert.Equal("", view.Tables[1].Title);
        Assert.Equal(new[] { "PR", "Title", "Author", "API-09", "API-10", "Findings", "USD" }, view.Tables[1].Columns);
        Assert.Equal("🟡 4 · ⚪ 8", view.Tables[1].Rows[0][5]);
        Assert.Equal("1 / 2", view.Tables[1].Rows[2][3]);
    }

    [Fact]
    public void Wide_view_keeps_every_category_in_one_matrix_with_rule_and_pull_request_ids()
    {
        var reviews = Wide(out var rules);

        var (hits, _) = ReviewOverview.Build("app", reviews, rules, null, all: false, Now, wide: true);
        var (full, _) = ReviewOverview.Build("app", reviews, rules, null, all: true, Now, wide: true);

        var table = Assert.Single(hits.Tables);
        Assert.Equal(4 + 10 + 2, table.Columns.Count);
        Assert.Equal(new string?[] { null, null, null, null, "API-01", "API-02" }, table.RuleIds!.Take(6));
        Assert.Equal("API-02 ᵒ", table.Columns[5]);
        Assert.Equal(new int?[] { 42, 41, null }, table.PullRequests);
        var matrix = Assert.Single(full.Tables);
        Assert.Equal(3 + 10 + 2, matrix.Columns.Count);
        Assert.Equal(matrix.Columns.Count, matrix.RuleIds!.Count);
        Assert.Equal(matrix.Rows.Count, matrix.PullRequests!.Count);
    }

    [Fact]
    public void Page_shows_every_rule_as_a_column_and_links_the_pull_request()
    {
        var reviews = Wide(out var rules);

        var page = ReviewOverview.Page("app", reviews, rules, null, Now);

        Assert.StartsWith("<!DOCTYPE html>", page, StringComparison.Ordinal);
        Assert.All(rules.Keys, id => Assert.Contains($"title=\"{id} Rule {id}\"", page, StringComparison.Ordinal));
        Assert.Contains($"href=\"{Url}/pullrequest/42\"", page, StringComparison.Ordinal);
        Assert.Contains("id=\"c-api\"", page, StringComparison.Ordinal);
        Assert.Contains("default-src 'none'", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Page_encodes_every_text_of_a_review()
    {
        var evil = "<script>alert(1)</script>";
        var finding = Finding("DEMO-001", Severity.Major, evil) with { RuleTitle = evil, File = evil, Fix = evil, RuleUrl = "javascript:alert(1)" };
        var review = Review(42, evil, [Run("DEMO-001", RuleOutcome.Finding, 1)], [finding]) with { Author = evil };

        var page = ReviewOverview.Page("app", [(42, review)], Rules, null, Now);

        Assert.DoesNotContain(evil, page, StringComparison.Ordinal);
        Assert.DoesNotContain("javascript:", page, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Pull_request_without_review_is_named()
    {
        var (view, snapshot) = ReviewOverview.Build("app", [.. Sample(), (47, null)], Rules, null, all: false, Now);

        Assert.Contains("Not reviewed: #47", view.Notes);
        Assert.EndsWith("· 1 not reviewed", view.Status, StringComparison.Ordinal);
        Assert.DoesNotContain(47, snapshot.PullRequests);
    }

    [Fact]
    public void Header_shows_priced_sum_and_rest()
    {
        // One call of a model without price (a GitHub Copilot model) no longer hides the cost of the other calls.
        RuleRun[] runs = [Run("DEMO-001", RuleOutcome.Checked), new("DEMO-002", RuleOutcome.Checked, 0, "copilot/model-c", 10, 1, null)];
        var review = Review(41, "Fix login", runs) with { CostUsd = null };

        var (view, _) = ReviewOverview.Build("app", [(41, review)], Rules, null, all: true, Now);

        Assert.Contains("· 0.001 USD + 1 call without price ·", view.Header, StringComparison.Ordinal);
        Assert.Equal("0.001 + 1 call without price", Assert.Single(view.Tables).Rows[0][^1]);
    }

    [Fact]
    public void Review_saved_without_runs_is_read_from_skipped_errors_and_findings()
    {
        var review = new ReviewResult(Url, 42, "Old", "refs/heads/f", "s", "b", Url, null, ["DEMO-001", "DEMO-002", "DEMO-003"],
            ["DEMO-002 (no matching files)"], ["DEMO-003: timeout"], [Finding("DEMO-001", Severity.Major)], null);

        var (view, _) = ReviewOverview.Build("app", [(42, review)], Rules, null, all: true, Now);

        var row = Assert.Single(view.Tables).Rows[0];
        Assert.Equal(new[] { "#42", "Old", "", "🟡 1", "–", "×", "🟡 1", "?" }, row);
        Assert.Contains("· 0.000 USD + 1 call without price ·", view.Header, StringComparison.Ordinal);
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
