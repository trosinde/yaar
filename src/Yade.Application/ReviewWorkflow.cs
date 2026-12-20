using System.Globalization;
using System.Text.Json;
using Yade.Core;
using Yade.Core.Review;

namespace Yade.Application;

/// <summary>An open pull request with its last review and decisions.</summary>
/// <param name="Changed">The source commit moved since the last review: posting is refused until it is reviewed again.</param>
public sealed record PullRequestRow(PullRequestInfo PullRequest, ReviewResult? Review, bool Changed, int Findings, int Undecided)
{
    public bool Reviewed => Review is not null;

    /// <summary>Findings wait for a decision; after new commits the pull request is reviewed again first.</summary>
    public bool Waits => Undecided > 0 && !Changed;
}

/// <summary>A finding with its review; <paramref name="State"/> is what was decided on it, null while it waits for a
/// decision (change add-shared-triage).</summary>
public sealed record QueueItem(ReviewResult Review, ReviewFinding Finding, TriageState? State = null);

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
    /// <summary>The team's decisions are read again after this time (change add-shared-triage, design D7).</summary>
    private static readonly TimeSpan SharedFor = TimeSpan.FromMinutes(1);

    private readonly ReviewService _service;
    private readonly Project _project;
    private readonly YadeEnvironment _environment;
    private readonly TriageSharing _sharing;
    private readonly Lock _local = new();
    private readonly Lock _sharedGate = new();
    private readonly Lock _shareGate = new();
    private Dictionary<int, List<TriageEntry>> _shared = [];
    private DateTimeOffset? _synced;
    private Task _sharingTask = Task.CompletedTask;
    private SignedInUser? _me;
    private string? _sharingProblem;

    public ReviewWorkflow(YadeEnvironment environment, Project project, string? apiVersion = null, string? reviewsFolder = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(project);
        _project = project;
        _environment = environment;
        _service = new ReviewService(environment, project.Repository, apiVersion, reviewsFolder);
        _sharing = new TriageSharing(environment, project.Rules);
    }

    public string Reviews => _service.Reviews;

    /// <summary>Model calls at the same time within one pull request (change add-manager-parallel); pull requests are
    /// reviewed one after the other.</summary>
    public int Parallel { get; set; } = new ReviewRunOptions().Parallel;

    /// <summary>Open pull requests into the target branch with their saved review and decisions, newest first.</summary>
    public IReadOnlyList<PullRequestRow> PullRequests()
    {
        var open = _service.OpenPullRequests(_project.Branch);
        Sync();
        var tolerance = Tolerance();
        return [.. open.OrderByDescending(p => p.Id).Select(p => Row(p, tolerance))];
    }

    private PullRequestRow Row(PullRequestInfo pr, int tolerance)
    {
        var review = SavedReview(pr.Id);
        if (review is null)
        {
            return new PullRequestRow(pr, null, false, 0, 0);
        }

        var decided = TriageMatch.Assign(review.SourceCommit, review.Findings, Decisions(pr.Id), tolerance);
        var undecided = review.Findings.Count(f => !decided.ContainsKey(f.Number));
        return new PullRequestRow(pr, review, !pr.SourceCommit.Equals(review.SourceCommit, StringComparison.OrdinalIgnoreCase),
            review.Findings.Count, undecided);
    }

    /// <summary>The saved review of a pull request, or null.</summary>
    public ReviewResult? SavedReview(int pullRequest) =>
        File.Exists(ReviewStore.PathOf(Reviews, _project.Repository, pullRequest)) ? _service.Load(pullRequest) : null;

    /// <summary>"Rules in this review: DEMO-001 · 1 finding · DEMO-004 · nothing found · DEMO-003 · no matching file":
    /// what each rule of the review did, findings first (change polish-finding-queue); null for a review saved before the
    /// rules were recorded.</summary>
    public static string? RulesInReview(ReviewResult review)
    {
        ArgumentNullException.ThrowIfNull(review);
        if (review.Runs is not { Count: > 0 } runs)
        {
            return null;
        }

        static string Outcome(RuleRun run) => run.Outcome switch
        {
            RuleOutcome.Finding => run.Findings == 1 ? "1 finding" : string.Create(CultureInfo.InvariantCulture, $"{run.Findings} findings"),
            RuleOutcome.Checked => "nothing found",
            RuleOutcome.NotApplicable => "no matching file",
            _ => "failed",
        };
        var ordered = runs
            .OrderBy(r => r.Outcome switch { RuleOutcome.Finding => 0, RuleOutcome.Checked => 1, RuleOutcome.NotApplicable => 3, _ => 2 })
            .ThenBy(r => r.RuleId, StringComparer.Ordinal);
        return "Rules in this review: " + string.Join(" · ", ordered.Select(r => r.RuleId + " " + Outcome(r)));
    }

    /// <summary>Every saved review of a pull request, one per source commit, oldest first (change add-report-fixed-before-merge).</summary>
    public IReadOnlyList<ReviewResult> History(int pullRequest) => ReviewStore.History(Reviews, _project.Repository, pullRequest);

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
        var cost = result.CostUsd is not null || ReviewCost.Unpriced(result) > 0 || ReviewCost.Priced(result) > 0 ? " · " + ReviewCost.Text(result) : "";
        return result.Errors.Count > 0 ? string.Create(CultureInfo.InvariantCulture, $"{result.Errors.Count} errors{cost}")
            : result.Findings.Count == 0 ? (result.Rules.Count == 0 ? "no rule applies" : "✓ clean") + cost
            : string.Create(CultureInfo.InvariantCulture, $"{result.Findings.Count} findings{cost}");
    }

    /// <summary>Undecided findings of the saved reviews of <paramref name="pullRequests"/>: critical first, then by
    /// level (higher first), pull request and number.</summary>
    public IReadOnlyList<QueueItem> Queue(IEnumerable<int> pullRequests) => [.. Findings(pullRequests).Where(i => i.State is null)];

    /// <summary>All findings of the saved reviews of <paramref name="pullRequests"/>, in the order of <see cref="Queue"/>,
    /// each with what the team decided on it (change add-shared-triage): the decisions on this computer and on the branch
    /// <c>yade-stats</c>, and YADE comments already on the pull request.</summary>
    public IReadOnlyList<QueueItem> Findings(IEnumerable<int> pullRequests)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        Sync();
        var tolerance = Tolerance();
        var items = new List<QueueItem>();
        foreach (var id in pullRequests.Distinct())
        {
            if (SavedReview(id) is not { } review)
            {
                continue;
            }

            var decisions = Decisions(id).ToList();
            if (review.Findings.Count > 0)
            {
                decisions.AddRange(Commented(review, review.Findings));
            }

            var decided = TriageMatch.Assign(review.SourceCommit, review.Findings, decisions, tolerance);
            var findings = ReviewService.WikiLinks(review.Findings, _project.Rules);
            items.AddRange(findings.Select(f => new QueueItem(review, f,
                decided.TryGetValue(f.Number, out var list) ? TriageMatch.State(list, IsMe) : null)));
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
    /// records the decision with the signed-in person and shares it in the background (change add-shared-triage). A finding
    /// that a YADE comment already covers is not posted again. A finding decided before gets the new decision: a posted
    /// comment is withdrawn (thread answered "Withdrawn: …" and closed), a test case from "wrong" is taken back; changing
    /// someone else's decision needs a <paramref name="reason"/>. Returns what happened, for the user.</summary>
    public string Decide(QueueItem item, TriageDecision decision, string? reason)
    {
        ArgumentNullException.ThrowIfNull(item);
        var number = item.Finding.Number.ToString(CultureInfo.InvariantCulture);
        var pr = item.Review.PullRequest;
        var before = StateOf(item);
        if (before is not null && before.Latest.Decision == decision)
        {
            return decision == TriageDecision.Post
                ? string.Create(CultureInfo.InvariantCulture, $"Already on pull request {pr}.")
                : "Already " + before.Word + (before.ByOther && before.Latest.By is { Length: > 0 } by ? " by " + by : "") + ".";
        }

        if (before is { ByOther: true } && string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("A reason is needed to change a decision of " + (before.Latest.By ?? "someone else") + ".", nameof(reason));
        }

        var undone = before is null ? "" : Undo(item, before.Latest, reason);
        string? added = null;
        var text = decision switch
        {
            TriageDecision.Post => PostOne(item, number),
            TriageDecision.Wrong => WrongOne(pr, number, reason, out added),
            _ => "Skipped.",
        };
        var me = Me();
        lock (_local)
        {
            TriageStore.Record(Reviews, _project.Repository, pr,
                new TriageEntry(item.Review.SourceCommit, item.Finding.RuleId, item.Finding.File, item.Finding.Line, decision, reason,
                    DateTimeOffset.UtcNow, me.Name, me.Id, TriageRecord.NewId(), Case: added));
        }

        ShareInBackground();
        return undone.Length > 0 ? undone + " " + text : text;
    }

    /// <summary>What counts for the finding right now: the decisions on this computer and of the team, and YADE comments on
    /// the pull request; null while open.</summary>
    private TriageState? StateOf(QueueItem item)
    {
        var decisions = Decisions(item.Review.PullRequest).Concat(Commented(item.Review, item.Review.Findings));
        var assigned = TriageMatch.Assign(item.Review.SourceCommit, item.Review.Findings, decisions, Tolerance());
        return assigned.TryGetValue(item.Finding.Number, out var list) ? TriageMatch.State(list, IsMe) : null;
    }

    /// <summary>Takes back what the decision before did: a posted comment is answered "Withdrawn: …" and closed, the test
    /// case of "wrong" is deleted from the rule folder (published with the next feedback). Skip leaves nothing to take back.</summary>
    private string Undo(QueueItem item, TriageEntry before, string? reason)
    {
        var pr = item.Review.PullRequest;
        switch (before.Decision)
        {
            case TriageDecision.Post:
                var ids = TriageMatch.CommentThreads(item.Review, item.Finding, ThreadsOf(pr), Tolerance());
                foreach (var id in ids)
                {
                    _service.Withdraw(pr, id, TriageMatch.WithdrawnReply(item.Finding.RuleId, reason));
                }

                return ids.Count > 0 ? "Comment withdrawn." : "No YADE comment found to withdraw.";
            case TriageDecision.Wrong when before.Case is { Length: > 0 } relative:
                return TriageMatch.TakeBackCase(_project.Rules, relative)
                    ? "Test case " + relative + " taken back."
                    : "The test case " + relative + " is not in your rule folder; remove it in the feedback pull request.";
            default:
                return "";
        }
    }

    private string PostOne(QueueItem item, string number)
    {
        var pr = item.Review.PullRequest;
        var comments = Commented(item.Review, [item.Finding]);
        if (comments.Count > 0 && TriageMatch.Assign(item.Review.SourceCommit, [item.Finding], comments, Tolerance()).Count > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Already on pull request {pr}.");
        }

        var posted = 0;
        _service.Apply(pr, [number], _ => posted++, _project.Rules, Wiki().Settings);
        return posted == 1 ? string.Create(CultureInfo.InvariantCulture, $"Posted on pull request {pr}.") : "Nothing posted.";
    }

    private string WrongOne(int pr, string number, string? reason, out string? added)
    {
        if (_service.FalsePositive(_project.Rules, pr, [number], reason) is [var first, ..])
        {
            added = first.File;
            return $"{first.RuleId}: test case '{first.Name}' added.";
        }

        added = null;
        return "No test case added.";
    }

    private IReadOnlyList<PullRequestThread> ThreadsOf(int pullRequest)
    {
        try
        {
            return _service.Threads(pullRequest);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
        {
            return [];
        }
    }

    /// <summary>YADE comments on the pull request for <paramref name="findings"/> as "posted" decisions (design D5); none
    /// when Azure DevOps does not answer.</summary>
    private IReadOnlyList<TriageEntry> Commented(ReviewResult review, IReadOnlyList<ReviewFinding> findings)
    {
        try
        {
            return TriageMatch.FromComments(review.SourceCommit, _service.Threads(review.PullRequest), findings);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
        {
            return [];
        }
    }

    /// <summary>The lines a shared decision may be off, from <c>triage.lineTolerance</c>.</summary>
    private int Tolerance() => Directory.Exists(_project.Rules) ? RuleConfigFile.Load(_project.Rules).Triage.LineTolerance : TriageSettings.Default.LineTolerance;

    /// <summary>The person signed in to Azure DevOps; the Windows user when the server names none (design D6).</summary>
    public SignedInUser Me()
    {
        if (_me is { } known)
        {
            return known;
        }

        SignedInUser? user = null;
        try
        {
            user = _service.CurrentUser();
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
        {
            // The name of the computer's user is enough to show who decided.
        }

        return _me = user ?? new SignedInUser(System.Environment.UserName, null);
    }

    private bool IsMe(TriageEntry entry)
    {
        if (entry.By is null && entry.ById is null)
        {
            return true;
        }

        var me = Me();
        return (entry.ById is not null && me.Id is not null && entry.ById.Equals(me.Id, StringComparison.OrdinalIgnoreCase))
            || string.Equals(entry.By, me.Name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Why decisions are not shared right now (no answer from the rule repository, no rights); null when they are,
    /// or when they stay on the computer by choice.</summary>
    public string? SharingProblem
    {
        get
        {
            lock (_sharedGate)
            {
                return _sharingProblem;
            }
        }
    }

    /// <summary>Decisions made on this computer that are not on the branch <c>yade-stats</c> yet; 0 when decisions are not
    /// shared at all.</summary>
    public int NotShared()
    {
        if (_sharing.Remote() is null)
        {
            return 0;
        }

        lock (_local)
        {
            return TriageStore.PullRequests(Reviews, _project.Repository)
                .Sum(pr => TriageStore.Load(Reviews, _project.Repository, pr).Count(e => !e.Shared));
        }
    }

    /// <summary>The sharing that runs after the last decision; tests and the scheduled run wait for it.</summary>
    public Task Sharing
    {
        get
        {
            lock (_shareGate)
            {
                return _sharingTask;
            }
        }
    }

    private void ShareInBackground()
    {
        lock (_shareGate)
        {
            _sharingTask = _sharingTask.ContinueWith(_ => Share(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }

    /// <summary>Pushes the decisions not shared yet and reads the team's decisions of this repository, at most once a minute
    /// unless <paramref name="force"/> (design D7). Never throws; a problem is kept in <see cref="SharingProblem"/>.</summary>
    public void Sync(bool force = false)
    {
        lock (_sharedGate)
        {
            if (!force && _synced is { } at && DateTimeOffset.UtcNow - at < SharedFor)
            {
                return;
            }

            _synced = DateTimeOffset.UtcNow;
        }

        var remote = _sharing.Remote();
        if (remote is null)
        {
            lock (_sharedGate)
            {
                _shared = [];
                _sharingProblem = null;
            }

            return;
        }

        try
        {
            Push(remote);
            var problems = new List<string>();
            var shared = _sharing.Read(remote, _project.Repository, problems)
                .GroupBy(r => r.PullRequest)
                .ToDictionary(g => g.Key, g => g.Select(r => r.ToEntry()).ToList());
            lock (_sharedGate)
            {
                _shared = shared;
                _sharingProblem = null;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            lock (_sharedGate)
            {
                _sharingProblem = ex.Message;
            }
        }
    }

    /// <summary>Pushes the decisions not shared yet; never throws.</summary>
    private void Share()
    {
        var remote = _sharing.Remote();
        if (remote is null)
        {
            return;
        }

        try
        {
            Push(remote);
            lock (_sharedGate)
            {
                _sharingProblem = null;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            lock (_sharedGate)
            {
                _sharingProblem = ex.Message;
            }
        }
    }

    /// <summary>Gives the local decisions not shared yet an id and a person (decisions from before change add-shared-triage
    /// are this computer's user's), pushes them and marks them shared (design D3).</summary>
    private void Push(string remote)
    {
        foreach (var pr in TriageStore.PullRequests(Reviews, _project.Repository))
        {
            List<TriageEntry> pending;
            lock (_local)
            {
                var entries = TriageStore.Load(Reviews, _project.Repository, pr);
                if (entries.All(e => e.Shared))
                {
                    continue;
                }

                var me = Me();
                var complete = entries
                    .Select(e => e.Shared ? e : e with { Id = e.Id ?? TriageRecord.NewId(), By = e.By ?? me.Name, ById = e.ById ?? me.Id })
                    .ToList();
                TriageStore.Save(Reviews, _project.Repository, pr, complete);
                pending = [.. complete.Where(e => !e.Shared)];
            }

            _sharing.Push(remote, [.. pending.Select(e => TriageRecord.From(_project.Repository, pr, e))]);
            var pushed = pending.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            lock (_local)
            {
                var now = TriageStore.Load(Reviews, _project.Repository, pr);
                TriageStore.Save(Reviews, _project.Repository, pr, [.. now.Select(e => e.Id is not null && pushed.Contains(e.Id) ? e with { Shared = true } : e)]);
            }
        }
    }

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

    /// <summary>The decisions on a pull request: those made on this computer and those of the team on the branch
    /// <c>yade-stats</c> (read by <see cref="Sync"/>); per finding and commit only the newest of each person, line for
    /// line, so a report does not count a decision twice.</summary>
    public IReadOnlyList<TriageEntry> Decisions(int pullRequest)
    {
        IReadOnlyList<TriageEntry> local;
        lock (_local)
        {
            local = TriageStore.Load(Reviews, _project.Repository, pullRequest);
        }

        List<TriageEntry> shared;
        lock (_sharedGate)
        {
            shared = _shared.TryGetValue(pullRequest, out var list) ? list : [];
        }

        var ids = local.Select(e => e.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return [.. local.Concat(shared.Where(e => e.Id is null || !ids.Contains(e.Id)))
            .GroupBy(e => (Commit: e.SourceCommit.ToUpperInvariant(), e.RuleId, e.File, e.Line, Person: (e.ById ?? e.By ?? "").ToUpperInvariant()))
            .Select(g => g.MaxBy(e => e.At)!)];
    }

    /// <summary>A problem the rule did not find becomes a bad case of the pull request.</summary>
    public string Missed(int pullRequest, string ruleId, string file, int? line) => _service.Missed(_project.Rules, pullRequest, ruleId, file, line).Name;

    /// <summary>The pull request in the Azure DevOps web page; with <paramref name="file"/> its changes at that file.</summary>
    public string Url(int pullRequest, string? file = null) =>
        _project.Repository.TrimEnd('/') + "/pullrequest/" + pullRequest.ToString(CultureInfo.InvariantCulture)
        + (file is null ? "" : "?_a=files&path=" + Uri.EscapeDataString("/" + file.TrimStart('/')));

    public void Dispose() => _service.Dispose();
}
