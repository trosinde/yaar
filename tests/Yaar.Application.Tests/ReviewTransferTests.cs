using System.Globalization;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Review;

namespace Yaar.Application.Tests;

/// <summary>Review results from one computer to another (change add-review-transfer, decision 124). Synthetic data only.</summary>
public sealed class ReviewTransferTests : IDisposable
{
    private const string Repo = "https://devops.example.local/tfs/Coll/Demo/_git/app";
    private const string Other = "https://devops.example.local/tfs/Coll/Demo/_git/other";

    private static readonly string _commitA = new('a', 40);
    private static readonly string _commitB = new('b', 40);
    private static readonly string _base = new('c', 40);

    private readonly string _root = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly Clock _clock = new();

    private string ReviewsA => Path.Join(_root, "a", "reviews");

    private string ReviewsB => Path.Join(_root, "b", "reviews");

    private string File => Path.Join(_root, "export" + ReviewTransferService.Extension);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static ReviewResult Review(int pr, string commit, string repo = Repo, string? file = "src/Shop/Invoice.cs", int line = 5) =>
        new(repo, pr, "Add the invoice export", "refs/heads/f", commit, _base, repo, null, ["DEMO-001"], [], [],
            [new ReviewFinding(1, "DEMO-001", "Dispose fields", "L2", Severity.Major, RuleStatus.Observe, file, line, "The field is not disposed.", null, Code: "var stream = Open();")],
            0.40m, [new RuleRun("DEMO-001", RuleOutcome.Finding, 1, "m", 100, 20, 0.40m)]);

    private static void Save(string folder, ReviewResult review, DateTime saved)
    {
        ReviewStore.Save(folder, review);
        System.IO.File.SetLastWriteTimeUtc(ReviewStore.PathOf(folder, review.RepositoryUrl, review.PullRequest), saved);
        if (ReviewStore.HistoryFileOf(folder, review.RepositoryUrl, review.PullRequest, review.SourceCommit) is { } history)
        {
            System.IO.File.SetLastWriteTimeUtc(history, saved);
        }
    }

    private ReviewTransferService A => new(ReviewsA, _clock);

    private ReviewTransferService B => new(ReviewsB, _clock);

    [Fact]
    public void Export_holds_reviews_and_history_only()
    {
        Save(ReviewsA, Review(7, _commitA), new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
        Save(ReviewsA, Review(7, _commitB), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        Save(ReviewsA, Review(8, _commitA), new DateTime(2026, 12, 19, 11, 0, 0, DateTimeKind.Utc));
        System.IO.File.WriteAllText(Path.Join(ReviewsA, "triage-secret-triage.json"), "{\"reason\":\"synthetic decision\"}");

        var done = A.Export(File, "demo", [Repo]);

        Assert.Equal((2, 3), (done.PullRequests, done.Reviews));
        var text = System.IO.File.ReadAllText(File);
        Assert.DoesNotContain("synthetic decision", text, StringComparison.Ordinal);
        var root = JsonNode.Parse(text)!.AsObject();
        Assert.Equal(ReviewTransferService.Format, root["format"]!.GetValue<string>());
        Assert.Contains("var stream = Open();", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_since_leaves_older_pull_requests_out()
    {
        Save(ReviewsA, Review(7, _commitA), new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc));
        Save(ReviewsA, Review(8, _commitA), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));

        var done = A.Export(File, "demo", [Repo], new ReviewExportOptions(Since: new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero)));

        Assert.Equal(1, done.PullRequests);
    }

    [Fact]
    public void New_review_is_imported_marked_and_with_its_saved_time()
    {
        var saved = new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);
        Save(ReviewsA, Review(7, _commitA), saved);
        A.Export(File, "demo", [Repo]);

        var plan = B.Open(File, [Repo]);
        var row = Assert.Single(plan.Rows);
        Assert.Equal((ReviewImportState.New, true), (row.State, row.ChosenAtFirst));

        var done = B.Import(plan, [row.Key]);

        Assert.Equal(1, done.PullRequests);
        var imported = ReviewStore.Load(ReviewsB, Repo, 7);
        Assert.NotNull(imported.Imported);
        Assert.Equal(_commitA, imported.SourceCommit);
        Assert.Equal(saved, System.IO.File.GetLastWriteTimeUtc(ReviewStore.PathOf(ReviewsB, Repo, 7)));
    }

    [Fact]
    public void Newer_review_replaces_the_latest_one()
    {
        Save(ReviewsB, Review(7, _commitA), new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
        Save(ReviewsA, Review(7, _commitB), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);

        var plan = B.Open(File, [Repo]);
        Assert.Equal(ReviewImportState.Newer, Assert.Single(plan.Rows).State);
        B.Import(plan, [plan.Rows[0].Key]);

        Assert.Equal(_commitB, ReviewStore.Load(ReviewsB, Repo, 7).SourceCommit);
        Assert.Equal(2, ReviewStore.History(ReviewsB, Repo, 7).Count);
    }

    [Fact]
    public void Older_review_goes_to_history_only()
    {
        Save(ReviewsB, Review(7, _commitB), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        Save(ReviewsA, Review(7, _commitA), new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);

        var plan = B.Open(File, [Repo]);
        var row = Assert.Single(plan.Rows);
        Assert.Equal((ReviewImportState.Older, false), (row.State, row.ChosenAtFirst));
        B.Import(plan, [row.Key]);

        Assert.Equal(_commitB, ReviewStore.Load(ReviewsB, Repo, 7).SourceCommit);
        Assert.Null(ReviewStore.Load(ReviewsB, Repo, 7).Imported);
        Assert.Contains(ReviewStore.History(ReviewsB, Repo, 7), r => r.SourceCommit == _commitA && r.Imported is not null);
    }

    [Fact]
    public void Same_commit_cannot_be_chosen()
    {
        Save(ReviewsB, Review(7, _commitA), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        Save(ReviewsA, Review(7, _commitA), new DateTime(2026, 12, 19, 11, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);

        var row = Assert.Single(B.Open(File, [Repo]).Rows);

        Assert.Equal((ReviewImportState.Same, false), (row.State, row.CanChoose));
    }

    [Fact]
    public void Unknown_repository_is_not_possible()
    {
        Save(ReviewsA, Review(7, _commitA, repo: Other), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Other]);

        var plan = B.Open(File, [Repo]);
        var row = Assert.Single(plan.Rows);
        B.Import(plan, [row.Key]);

        Assert.Equal("not possible", row.StateText);
        Assert.False(Directory.Exists(ReviewsB) && Directory.EnumerateFiles(ReviewsB, "*", SearchOption.AllDirectories).Any());
    }

    [Theory]
    [InlineData("../../x.cs")]
    [InlineData("/etc/x")]
    public void Path_outside_the_repository_is_not_possible(string path)
    {
        Save(ReviewsA, Review(7, _commitA, file: path), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);

        var row = Assert.Single(B.Open(File, [Repo]).Rows);

        Assert.Equal("not possible", row.StateText);
        Assert.Contains("outside the repository", row.Blocked, StringComparison.Ordinal);
    }

    [Fact]
    public void Pull_request_number_must_be_positive()
    {
        Save(ReviewsA, Review(7, _commitA), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);
        System.IO.File.WriteAllText(File, System.IO.File.ReadAllText(File).Replace("\"PullRequest\": 7", "\"PullRequest\": -7", StringComparison.Ordinal));

        Assert.Equal("not possible", Assert.Single(B.Open(File, [Repo]).Rows).StateText);
    }

    [Fact]
    public void Other_file_is_refused()
    {
        Directory.CreateDirectory(_root);
        System.IO.File.WriteAllText(File, "{\"format\":\"yaar-settings/1\"}");

        Assert.Throws<InvalidOperationException>(() => B.Open(File, [Repo]));
    }

    [Fact]
    public void Failing_write_changes_nothing()
    {
        Save(ReviewsA, Review(7, _commitB), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        Save(ReviewsA, Review(8, _commitB), new DateTime(2026, 12, 19, 11, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);
        var plan = B.Open(File, [Repo]);
        // A folder where the review of pull request 8 has to go makes its write fail after the one of pull request 7.
        Directory.CreateDirectory(ReviewStore.PathOf(ReviewsB, Repo, 8));

        Assert.Throws<InvalidOperationException>(() => B.Import(plan, [.. plan.Rows.Select(r => r.Key)]));

        Assert.False(System.IO.File.Exists(ReviewStore.PathOf(ReviewsB, Repo, 7)));
    }

    [Fact]
    public void Import_writes_no_usage()
    {
        Save(ReviewsA, Review(7, _commitA), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);
        var plan = B.Open(File, [Repo]);

        B.Import(plan, [plan.Rows[0].Key]);

        Assert.DoesNotContain(Directory.EnumerateFiles(Path.Join(_root, "b"), "*", SearchOption.AllDirectories),
            f => f.Contains("stats", StringComparison.OrdinalIgnoreCase) || f.Contains("outbox", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Imported_review_costs_nothing_today()
    {
        var now = new DateTimeOffset(2026, 12, 21, 15, 0, 0, TimeSpan.Zero);
        var own = Review(7, _commitA);
        var imported = Review(8, _commitA) with { Imported = new ReviewImport(now.AddHours(-3), now.AddHours(-1)) };

        var pulse = ReportingService.Pulse([(own, now.AddHours(-2)), (imported, now.AddHours(-1))], new HashSet<string>(StringComparer.Ordinal), now);

        Assert.Equal(("0.40 USD", "1 model call in reviews"), (pulse.TodayText, pulse.TodayNote));
        Assert.Equal(2, pulse.Reviewed);
    }

    [Fact]
    public void Own_review_replaces_imported()
    {
        Save(ReviewsA, Review(7, _commitA), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);
        var plan = B.Open(File, [Repo]);
        B.Import(plan, [plan.Rows[0].Key]);

        ReviewStore.Save(ReviewsB, Review(7, _commitA));

        Assert.Null(ReviewStore.Load(ReviewsB, Repo, 7).Imported);
    }

    [Fact]
    public void Imported_review_counts_as_reviewed_for_the_schedule()
    {
        Save(ReviewsA, Review(7, _commitA), new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc));
        A.Export(File, "demo", [Repo]);
        var plan = B.Open(File, [Repo]);
        B.Import(plan, [plan.Rows[0].Key]);

        var pullRequest = new PullRequestInfo(7, "Add the invoice export", "Synthetic Author", "refs/heads/f", "refs/heads/main", _commitA, _base, DateTimeOffset.UnixEpoch, Repo);

        Assert.True(ReviewSchedule.IsCurrent(ReviewStore.Load(ReviewsB, Repo, 7), pullRequest));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
