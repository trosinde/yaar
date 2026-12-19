using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Review;

namespace Yade.Application;

/// <summary>A decision on a finding in the manager's queue.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TriageDecision>))]
public enum TriageDecision
{
    Post,
    Wrong,
    Skip,
}

/// <summary>One decision: the finding's key (source commit, rule, file, line), the decision, an optional reason and the
/// time. Never code or finding text (change add-manager-review, design D1).</summary>
public sealed record TriageEntry(string SourceCommit, string RuleId, string? File, int? Line, TriageDecision Decision, string? Reason, DateTimeOffset At)
{
    public bool Matches(string sourceCommit, ReviewFinding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return SourceCommit.Equals(sourceCommit, StringComparison.OrdinalIgnoreCase) && RuleId == finding.RuleId
            && string.Equals(File, finding.File, StringComparison.Ordinal) && Line == finding.Line;
    }
}

/// <summary>Decisions per pull request in a file next to the saved review.</summary>
public static class TriageStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static string PathOf(string reviews, string repositoryUrl, int pullRequest) =>
        Path.Join(reviews, CacheLayout.Key(new Uri(repositoryUrl)) + "-pr" + pullRequest.ToString(CultureInfo.InvariantCulture) + "-triage.json");

    public static IReadOnlyList<TriageEntry> Load(string reviews, string repositoryUrl, int pullRequest)
    {
        var file = PathOf(reviews, repositoryUrl, pullRequest);
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<List<TriageEntry>>(File.ReadAllText(file), Json) ?? [] : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Adds a decision; a decision on the same finding of the same commit replaces the older one.</summary>
    public static void Record(string reviews, string repositoryUrl, int pullRequest, TriageEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var all = Load(reviews, repositoryUrl, pullRequest)
            .Where(e => !(e.SourceCommit == entry.SourceCommit && e.RuleId == entry.RuleId && e.File == entry.File && e.Line == entry.Line))
            .Append(entry)
            .ToList();
        Directory.CreateDirectory(reviews);
        File.WriteAllText(PathOf(reviews, repositoryUrl, pullRequest), JsonSerializer.Serialize(all, Json));
    }
}

/// <summary>An open pull request with its last review and decisions.</summary>
/// <param name="Changed">The source commit moved since the last review: posting is refused until it is reviewed again.</param>
public sealed record PullRequestRow(PullRequestInfo PullRequest, ReviewResult? Review, bool Changed, int Findings, int Undecided)
{
    public bool Reviewed => Review is not null;

    /// <summary>Findings wait for a decision; after new commits the pull request is reviewed again first.</summary>
    public bool Waits => Undecided > 0 && !Changed;
}

/// <summary>A finding waiting for a decision, with its review.</summary>
public sealed record QueueItem(ReviewResult Review, ReviewFinding Finding);

/// <summary>Result of reviewing one pull request in a run.</summary>
public sealed record ReviewRunLine(int PullRequest, string Title, string Result, bool Skipped, bool Failed);

/// <summary>Step of a review run (change add-manager-progress-ring, design D2): <paramref name="Index"/> pull requests
/// of <paramref name="Count"/> are done; <paramref name="Progress"/> is the progress of the current one (null while
/// it is read).</summary>
public sealed record ReviewStep(int PullRequest, int Index, int Count, ReviewProgress? Progress)
{
    /// <summary>"#12 · 3 of 9 rules".</summary>
    public string Text => ReviewWorkflow.Step(PullRequest, Progress);

    /// <summary>Part of the run done, 0 to 1.</summary>
    public double Fraction => Count <= 0 ? 0
        : Math.Clamp((Index + (Progress is { Phase: ReviewPhase.Rules, Total: > 0 } p ? (double)p.Done / p.Total : 0)) / Count, 0, 1);
}

/// <summary>What pushing the usage records after a run did (change add-direct-push, design D1).</summary>
/// <param name="Pushed">Records new on the branch <c>yade-stats</c>.</param>
/// <param name="Problem">Why the records stay in the outbox; null when nothing went wrong.</param>
public sealed record UsagePush(int Pushed, string? Problem)
{
    /// <summary>"usage statistics: 3 records pushed to yade-stats", or why they stay local.</summary>
    public string Text => Problem is not null
        ? "usage statistics stay local until the next collection: " + Problem
        : Pushed == 0 ? "usage statistics: nothing new to push"
        : string.Create(CultureInfo.InvariantCulture, $"usage statistics: {Pushed} records pushed to yade-stats");
}

/// <summary>The rules of a run and the most model calls.</summary>
public sealed record ReviewEstimate(int Rules, int PullRequests, int Calls);

/// <summary>The review of the manager for one project (change add-manager-review, design D2): pull request rows, runs over
/// several pull requests, the queue of undecided findings, decisions, excerpts, overview, missed problems.</summary>
public sealed class ReviewWorkflow : IDisposable
{
    private readonly ReviewService _service;
    private readonly Project _project;
    private readonly YadeEnvironment _environment;

    public ReviewWorkflow(YadeEnvironment environment, Project project, string? apiVersion = null, string? reviewsFolder = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(project);
        _project = project;
        _environment = environment;
        _service = new ReviewService(environment, project.Repository, apiVersion, reviewsFolder);
    }

    public string Reviews => _service.Reviews;

    /// <summary>Model calls at the same time within one pull request (change add-manager-parallel); pull requests are
    /// reviewed one after the other.</summary>
    public int Parallel { get; set; } = new ReviewRunOptions().Parallel;

    /// <summary>Open pull requests into the target branch with their saved review and decisions, newest first.</summary>
    public IReadOnlyList<PullRequestRow> PullRequests()
    {
        return [.. _service.OpenPullRequests(_project.Branch).OrderByDescending(p => p.Id).Select(Row)];
    }

    private PullRequestRow Row(PullRequestInfo pr)
    {
        var review = SavedReview(pr.Id);
        if (review is null)
        {
            return new PullRequestRow(pr, null, false, 0, 0);
        }

        var decisions = TriageStore.Load(Reviews, _project.Repository, pr.Id);
        var undecided = review.Findings.Count(f => !decisions.Any(d => d.Matches(review.SourceCommit, f)));
        return new PullRequestRow(pr, review, !pr.SourceCommit.Equals(review.SourceCommit, StringComparison.OrdinalIgnoreCase),
            review.Findings.Count, undecided);
    }

    /// <summary>The saved review of a pull request, or null.</summary>
    public ReviewResult? SavedReview(int pullRequest) =>
        File.Exists(ReviewStore.PathOf(Reviews, _project.Repository, pullRequest)) ? _service.Load(pullRequest) : null;

    /// <summary>Rules the selection takes and the most calls for <paramref name="pullRequests"/>.</summary>
    public ReviewEstimate Estimate(ReviewSelection selection, int pullRequests)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var rules = Reviewer.Select(RuleLoader.Load(_project.Rules).Rules, selection.RuleId, selection.Set, selection.Category, selection.Status).Count;
        return new ReviewEstimate(rules, pullRequests, rules * pullRequests);
    }

    /// <summary>Reviews the pull requests one after the other and saves each review; posts nothing. With
    /// <paramref name="skipUnchanged"/> a pull request whose source commit is the one of its saved review is skipped.</summary>
    public IReadOnlyList<ReviewRunLine> Run(
        IReadOnlyList<PullRequestInfo> pullRequests, ReviewSelection selection, bool skipUnchanged, string version,
        Action<ReviewRunLine>? done = null, IProgress<ReviewStep>? steps = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        var lines = new List<ReviewRunLine>();
        var count = pullRequests.Count;
        foreach (var (pr, index) in pullRequests.Select((p, i) => (p, i)))
        {
            cancel.ThrowIfCancellationRequested();
            ReviewRunLine line;
            if (skipUnchanged && SavedReview(pr.Id) is { } saved && saved.SourceCommit.Equals(pr.SourceCommit, StringComparison.OrdinalIgnoreCase))
            {
                line = new ReviewRunLine(pr.Id, pr.Title, "unchanged, result kept", true, false);
            }
            else
            {
                try
                {
                    steps?.Report(new ReviewStep(pr.Id, index, count, null));
                    var plan = _service.Plan(_project.Rules, pr.Id, selection);
                    var options = new ReviewRunOptions(Parallel: Math.Max(1, Parallel));
                    var id = pr.Id;
                    var result = _service.Run(plan, options, steps is null ? null : new StepReporter(p => steps.Report(new ReviewStep(id, index, count, p))), cancel);
                    cancel.ThrowIfCancellationRequested();
                    _service.Save(plan, result, options, version);
                    line = new ReviewRunLine(pr.Id, pr.Title, Describe(result), false, result.Errors.Count > 0);
                }
                catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException)
                {
                    line = new ReviewRunLine(pr.Id, pr.Title, "error: " + ex.Message, false, true);
                }
            }

            lines.Add(line);
            done?.Invoke(line);
        }

        return lines;
    }

    /// <summary>Pushes the usage records of this project's rule repository into its branch <c>yade-stats</c>, as
    /// <c>yade stats collect</c> does; called once at the end of a review run (change add-direct-push, design D1). Never
    /// throws: a problem leaves the records in the outbox for the daily collection. A rule folder without a remote
    /// <c>origin</c> records nothing, so there is nothing to push.</summary>
    public UsagePush CollectUsage()
    {
        var remote = _environment.Git.Run(_project.Rules, "remote", "get-url", "origin");
        if (!remote.Succeeded || remote.Output.Length == 0)
        {
            return new UsagePush(0, null);
        }

        try
        {
            var result = new StatsService(_environment).Collect(_project.Rules, null);
            var problem = result.Repositories.Select(r => r.Error).FirstOrDefault(e => e is not null) ?? (result.Problems.Count > 0 ? result.Problems[0] : null);
            return new UsagePush(result.Repositories.Sum(r => r.Stored - r.AlreadyThere), problem);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            return new UsagePush(0, ex.Message);
        }
    }

    /// <summary>"#12 · reading the pull request …", "#12 · fetching the repository …", "#12 · 3 of 9 rules".</summary>
    public static string Step(int pullRequest, ReviewProgress? progress) => progress switch
    {
        null => string.Create(CultureInfo.InvariantCulture, $"#{pullRequest} · reading the pull request …"),
        { Phase: ReviewPhase.Fetching } => string.Create(CultureInfo.InvariantCulture, $"#{pullRequest} · fetching the repository …"),
        _ => string.Create(CultureInfo.InvariantCulture, $"#{pullRequest} · {progress.Done} of {progress.Total} rules"),
    };

    private sealed class StepReporter(Action<ReviewProgress> report) : IProgress<ReviewProgress>
    {
        public void Report(ReviewProgress value) => report(value);
    }

    private static string Describe(ReviewResult result)
    {
        var cost = result.CostUsd is { } usd ? " · " + usd.ToString("0.000", CultureInfo.InvariantCulture) + " USD" : "";
        return result.Errors.Count > 0 ? string.Create(CultureInfo.InvariantCulture, $"{result.Errors.Count} errors{cost}")
            : result.Findings.Count == 0 ? (result.Rules.Count == 0 ? "no rule applies" : "✓ clean") + cost
            : string.Create(CultureInfo.InvariantCulture, $"{result.Findings.Count} findings{cost}");
    }

    /// <summary>Undecided findings of the saved reviews of <paramref name="pullRequests"/>: critical first, then by
    /// level (higher first), pull request and number.</summary>
    public IReadOnlyList<QueueItem> Queue(IEnumerable<int> pullRequests)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        var items = new List<QueueItem>();
        foreach (var id in pullRequests.Distinct())
        {
            if (SavedReview(id) is not { } review)
            {
                continue;
            }

            var decisions = TriageStore.Load(Reviews, _project.Repository, id);
            var findings = ReviewService.WikiLinks(review.Findings, _project.Rules);
            items.AddRange(findings.Where(f => !decisions.Any(d => d.Matches(review.SourceCommit, f))).Select(f => new QueueItem(review, f)));
        }

        return [.. items
            .OrderBy(i => i.Finding.Severity)
            .ThenByDescending(i => i.Finding.Level, StringComparer.Ordinal)
            .ThenBy(i => i.Review.PullRequest)
            .ThenBy(i => i.Finding.Number)];
    }

    private WikiAddress? _wiki;

    /// <summary>Where the wiki pages of the rules are (change show-wiki-link-in-findings): from <c>yade.json</c>, else asked
    /// from Azure DevOps. An address is kept, a missing one is looked for again.</summary>
    public WikiAddress Wiki() => _wiki is { Settings.PageUrl: not null } known ? known : _wiki = RuleDocsService.FindWiki(_environment, _project.Rules);

    /// <summary>The items with the wiki page of their rule at the address of <see cref="Wiki"/>.</summary>
    public IReadOnlyList<QueueItem> Linked(IReadOnlyList<QueueItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var findings = ReviewService.WikiLinks([.. items.Select(i => i.Finding)], _project.Rules, Wiki().Settings);
        return [.. items.Select((item, i) => item with { Finding = findings[i] })];
    }

    /// <summary>Posts (after the check that the pull request did not change), turns into a good case, or skips; then
    /// records the decision. Returns what happened, for the user.</summary>
    public string Decide(QueueItem item, TriageDecision decision, string? reason)
    {
        ArgumentNullException.ThrowIfNull(item);
        var number = item.Finding.Number.ToString(CultureInfo.InvariantCulture);
        var pr = item.Review.PullRequest;
        var text = decision switch
        {
            TriageDecision.Post => PostOne(pr, number),
            TriageDecision.Wrong => WrongOne(pr, number, reason),
            _ => "Skipped.",
        };
        TriageStore.Record(Reviews, _project.Repository, pr,
            new TriageEntry(item.Review.SourceCommit, item.Finding.RuleId, item.Finding.File, item.Finding.Line, decision, reason, DateTimeOffset.UtcNow));
        return text;
    }

    private string PostOne(int pr, string number)
    {
        var posted = 0;
        _service.Apply(pr, [number], _ => posted++, _project.Rules, Wiki().Settings);
        return posted == 1 ? string.Create(CultureInfo.InvariantCulture, $"Posted on pull request {pr}.") : "Nothing posted.";
    }

    private string WrongOne(int pr, string number, string? reason) =>
        _service.FalsePositive(_project.Rules, pr, [number], reason) is [var added, ..] ? $"{added.RuleId}: test case '{added.Name}' added." : "No test case added.";

    /// <summary>The code around the finding's line, read from the repository cache.</summary>
    public FindingExcerpt Excerpt(QueueItem item, int context = 3)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _service.Excerpts(item.Review, [item.Finding], context, null)[0];
    }

    /// <summary>The comment as it will be posted.</summary>
    public static string Comment(QueueItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Reviewer.Comment(item.Finding, item.Review.RulesCommit);
    }

    /// <summary>The overview of the saved reviews of the pull requests; also writes its HTML page.</summary>
    public OverviewResult Overview(IReadOnlyList<int> pullRequests, bool all, bool wide = false) => _service.Overview(_project.Rules, pullRequests, all, wide);

    /// <summary>Pull requests into the project's branch completed since <paramref name="since"/>.</summary>
    public IReadOnlyList<CompletedPullRequest> Completed(DateTimeOffset since) => _service.CompletedPullRequests(_project.Branch, since);

    /// <summary>Open pull requests into the project's branch.</summary>
    public IReadOnlyList<PullRequestInfo> Open() => _service.OpenPullRequests(_project.Branch);

    /// <summary>The comment threads of a pull request.</summary>
    public IReadOnlyList<PullRequestThread> Threads(int pullRequest) => _service.Threads(pullRequest);

    /// <summary>All saved reviews of the project's repository with the time they were saved.</summary>
    public IReadOnlyList<(ReviewResult Review, DateTimeOffset Saved)> SavedReviews()
    {
        var list = new List<(ReviewResult, DateTimeOffset)>();
        if (!Directory.Exists(Reviews))
        {
            return list;
        }

        var prefix = Path.GetFileName(ReviewStore.PathOf(Reviews, _project.Repository, 0)).Replace("pr0.json", "pr", StringComparison.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Reviews, prefix + "*.json"))
        {
            var number = Path.GetFileNameWithoutExtension(file)[prefix.Length..];
            if (int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var pr))
            {
                try
                {
                    list.Add((_service.Load(pr), File.GetLastWriteTimeUtc(file)));
                }
                catch (Exception ex) when (ex is InvalidOperationException or IOException or JsonException)
                {
                    // A broken file is left out of the reports.
                }
            }
        }

        return list;
    }

    /// <summary>The triage decisions of a pull request.</summary>
    public IReadOnlyList<TriageEntry> Decisions(int pullRequest) => TriageStore.Load(Reviews, _project.Repository, pullRequest);

    /// <summary>A problem the rule did not find becomes a bad case of the pull request.</summary>
    public string Missed(int pullRequest, string ruleId, string file, int? line) => _service.Missed(_project.Rules, pullRequest, ruleId, file, line).Name;

    /// <summary>The pull request in the Azure DevOps web page; with <paramref name="file"/> its changes at that file.</summary>
    public string Url(int pullRequest, string? file = null) =>
        _project.Repository.TrimEnd('/') + "/pullrequest/" + pullRequest.ToString(CultureInfo.InvariantCulture)
        + (file is null ? "" : "?_a=files&path=" + Uri.EscapeDataString("/" + file.TrimStart('/')));

    public void Dispose() => _service.Dispose();
}
