using System.Globalization;
using Yaar.Core;
using Yaar.Core.Review;

namespace Yaar.Application;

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
public sealed record QueueItem(ReviewResult Review, ReviewFinding Finding, TriageState? State = null)
{
    /// <summary>The other findings of its group, each with its own state (change add-finding-groups); empty for a finding of its own.</summary>
    public IReadOnlyList<QueueItem> Others { get; init; } = [];

    /// <summary>What all of them have in common; null for a finding of its own.</summary>
    public string? Cause { get; init; }

    /// <summary>The finding and those of its group.</summary>
    public IEnumerable<QueueItem> All => Others.Prepend(this);
}

/// <summary>Result of reviewing one pull request in a run.</summary>
public sealed record ReviewRunLine(int PullRequest, string Title, string Result, bool Skipped, bool Failed)
{
    /// <summary>What this run cost, without the results it kept (change rerun-missing-rules).</summary>
    public decimal CostUsd { get; init; }

    /// <summary>The rules that ran.</summary>
    public IReadOnlyList<string> Rules { get; init; } = [];
}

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
/// <param name="Pushed">Records new on the branch <c>yaar-stats</c>.</param>
/// <param name="Problem">Why the records stay in the outbox; null when nothing went wrong.</param>
public sealed record UsagePush(int Pushed, string? Problem)
{
    /// <summary>"usage statistics: 3 records pushed to yaar-stats", or why they stay local.</summary>
    public string Text => Problem is not null
        ? "usage statistics stay local until the next collection: " + Problem
        : Pushed == 0 ? "usage statistics: nothing new to push"
        : string.Create(CultureInfo.InvariantCulture, $"usage statistics: {Pushed} records pushed to yaar-stats");
}

/// <summary>The rules of a run and the most model calls.</summary>
public sealed record ReviewEstimate(int Rules, int PullRequests, int Calls)
{
    /// <summary>Pull requests left out, because every rule has a result (change rerun-missing-rules).</summary>
    public int Unchanged { get; init; }
}

/// <summary>The review of the manager for one project (change add-manager-review, design D2): pull request rows, runs over
/// several pull requests, the queue of undecided findings, decisions, excerpts, overview, missed problems.</summary>
public sealed class ReviewWorkflow : IDisposable
{
    /// <summary>The team's decisions are read again after this time (change add-shared-triage, design D7).</summary>
    private static readonly TimeSpan SharedFor = TimeSpan.FromMinutes(1);

    private readonly ReviewService _service;
    private readonly Project _project;
    private readonly YaarEnvironment _environment;
    private readonly TriageSharing _sharing;
    private readonly FindingDecisions _decisions;
    private readonly Lock _sharedGate = new();
    private readonly Lock _shareGate = new();
    private Dictionary<int, List<TriageEntry>> _shared = [];
    private DateTimeOffset? _synced;
    private Task _sharingTask = Task.CompletedTask;
    private SignedInUser? _me;
    private string? _sharingProblem;

    public ReviewWorkflow(YaarEnvironment environment, Project project, string? apiVersion = null, string? reviewsFolder = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(project);
        _project = project;
        _environment = environment;
        _service = new ReviewService(environment, project.Repository, apiVersion, reviewsFolder);
        _sharing = new TriageSharing(environment, project.Rules);
        _decisions = new FindingDecisions(_service, new TeamStore(this), project.Rules, Me, () => Wiki().Settings);
    }

    /// <summary>The decisions of this computer and of the team (change unify-finding-decisions): read together, kept in the
    /// local file, which is also the outbox for the branch.</summary>
    private sealed class TeamStore(ReviewWorkflow workflow) : ITriageStore
    {
        public IReadOnlyList<TriageEntry> Load(int pullRequest) => workflow.Decisions(pullRequest);

        public void Record(int pullRequest, TriageEntry entry, TriageEntry? replaced) =>
            TriageStore.Record(workflow.Reviews, workflow._project.Repository, pullRequest, entry);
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
        // What a person decides counts groups, not findings (change add-finding-groups, D11).
        var entries = FindingGroups.Fold<TriageDecision>(review, n => decided.TryGetValue(n, out var list) ? list.MaxBy(e => e.At)!.Decision : null);
        return new PullRequestRow(pr, review, !ReviewSchedule.IsCurrent(review, pr), entries.Count, entries.Count(e => !decided.ContainsKey(e.Finding.Number)));
    }

    /// <summary>The saved review of a pull request, or null.</summary>
    public ReviewResult? SavedReview(int pullRequest) =>
        _service.Saved(pullRequest);

    /// <summary>"Rules in this review: 1 with findings · 1 nothing found · 1 no matching file": the number of rules per
    /// outcome, in the order of <see cref="RuleGroups"/> (change change-finding-decision-area, D3); null for a review saved
    /// before the rules were recorded.</summary>
    public static string? RulesInReview(ReviewResult review)
    {
        var groups = RuleGroups(review);
        return groups.Count == 0 ? null
            : "Rules in this review: " + string.Join(" · ", groups.Select(g =>
                g.Rules.Count.ToString(CultureInfo.InvariantCulture) + " " + g.Name.ToLowerInvariant()));
    }

    /// <summary>The rules of the review in groups: with findings, failed, nothing found, no matching file. "Failed" comes
    /// second: such a rule did not check anything. Outcomes without a rule are left out; empty for a review saved before
    /// the rules were recorded.</summary>
    public static IReadOnlyList<RuleGroup> RuleGroups(ReviewResult review)
    {
        ArgumentNullException.ThrowIfNull(review);
        if (review.Runs is not { Count: > 0 } runs)
        {
            return [];
        }

        static int Order(RuleOutcome outcome) => outcome switch
        {
            RuleOutcome.Finding => 0,
            RuleOutcome.Checked => 2,
            RuleOutcome.NotApplicable => 3,
            _ => 1,
        };
        static string Name(int order) => order switch
        {
            0 => "With findings",
            1 => "Failed",
            2 => "Nothing found",
            _ => "No matching file",
        };
        return [.. runs.GroupBy(r => Order(r.Outcome)).OrderBy(g => g.Key)
            .Select(g => new RuleGroup(Name(g.Key), [.. g.OrderBy(r => r.RuleId, StringComparer.Ordinal).Select(r => new RuleInReview(r.RuleId, Detail(r)))]))];
    }

    /// <summary>Shown behind a rule whose model had to answer before it had read all it wanted (change fix-lost-rule-answers).</summary>
    public const string AtLimit = "reading limit reached";

    private static string Detail(RuleRun run)
    {
        var findings = run.Outcome != RuleOutcome.Finding ? "" : run.Findings == 1 ? "1 finding" : string.Create(CultureInfo.InvariantCulture, $"{run.Findings} findings");
        return !run.LimitReached ? findings : findings.Length == 0 ? AtLimit : findings + " · " + AtLimit;
    }

    /// <summary>Every saved review of a pull request, one per source commit, oldest first (change add-report-fixed-before-merge).</summary>
    public IReadOnlyList<ReviewResult> History(int pullRequest) => ReviewStore.History(Reviews, _project.Repository, pullRequest);

    /// <summary>Rules the selection takes and the most calls for <paramref name="pullRequests"/>.</summary>
    public ReviewEstimate Estimate(ReviewSelection selection, int pullRequests)
    {
        var rules = Selected(selection).Count;
        return new ReviewEstimate(rules, pullRequests, rules * pullRequests);
    }

    /// <summary>The most calls for <paramref name="pullRequests"/> when only the rules without a result run (change
    /// rerun-missing-rules).</summary>
    public ReviewEstimate EstimateMissing(ReviewSelection selection, IReadOnlyList<PullRequestInfo> pullRequests)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        var rules = Selected(selection);
        var missing = pullRequests.Select(p => ReviewSchedule.Missing(SavedReview(p.Id), p, rules).Rules.Count).ToList();
        return new ReviewEstimate(rules.Count, missing.Count(m => m > 0), missing.Sum()) { Unchanged = missing.Count(m => m == 0) };
    }

    private IReadOnlyList<Rule> Selected(ReviewSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        return Reviewer.Select(RuleLoader.Load(_project.Rules).Rules, selection.RuleId, selection.Set, selection.Category, selection.Status);
    }

    /// <summary>Reviews the pull requests one after the other and saves each review; posts nothing. With
    /// <paramref name="onlyMissing"/> only the rules without a valid result for the commit run, and a pull request without such a
    /// rule is skipped (change rerun-missing-rules). An <paramref name="automatic"/> run gives up on rules that keep failing.</summary>
    public IReadOnlyList<ReviewRunLine> Run(
        IReadOnlyList<PullRequestInfo> pullRequests, ReviewSelection selection, bool onlyMissing, string version,
        Action<ReviewRunLine>? done = null, IProgress<ReviewStep>? steps = null, bool automatic = false,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        var lines = new List<ReviewRunLine>();
        var count = pullRequests.Count;
        foreach (var (pr, index) in pullRequests.Select((p, i) => (p, i)))
        {
            cancel.ThrowIfCancellationRequested();
            ReviewRunLine line;
            try
            {
                if (onlyMissing && Unchanged(pr, selection, automatic) is { } kept)
                {
                    line = new ReviewRunLine(pr.Id, pr.Title, "unchanged, result kept" + kept.GivenUpNote, true, false);
                }
                else
                {
                    steps?.Report(new ReviewStep(pr.Id, index, count, null));
                    var plan = _service.Plan(_project.Rules, pr.Id, selection);
                    var missing = onlyMissing ? ReviewSchedule.Missing(SavedReview(pr.Id), plan.PullRequest, plan.Rules, automatic) : new MissingRules(plan.Rules, 0, 0);
                    plan = plan with { Rules = missing.Rules };
                    var options = new ReviewRunOptions(Parallel: Math.Max(1, Parallel));
                    var id = pr.Id;
                    var result = _service.Run(plan, options, steps is null ? null : new StepReporter(p => steps.Report(new ReviewStep(id, index, count, p))), cancel);
                    cancel.ThrowIfCancellationRequested();
                    var saved = _service.Save(plan, result, options, version);
                    line = new ReviewRunLine(pr.Id, pr.Title, Describe(result) + FindingGroupService.Note(saved.Review) + missing.Note, false, result.Errors.Count > 0)
                    {
                        CostUsd = ReviewCost.Priced(result) + (saved.Grouping?.CostUsd ?? 0m),
                        Rules = result.Rules,
                    };
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException)
            {
                line = new ReviewRunLine(pr.Id, pr.Title, "error: " + ex.Message, false, true);
            }

            lines.Add(line);
            done?.Invoke(line);
        }

        return lines;
    }

    /// <summary>The saved reviews of <paramref name="pullRequests"/> whose findings are not grouped yet, and what grouping them costs
    /// (change add-finding-groups, D13); none when grouping is switched off.</summary>
    public (IReadOnlyList<int> PullRequests, CostEstimate Cost) EstimateGrouping(IEnumerable<int> pullRequests)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        return _service.Ungrouped(_project.Rules, [.. pullRequests]);
    }

    /// <summary>Groups the findings of saved reviews without running a rule; returns what happened, for the user.</summary>
    public string GroupSaved(IReadOnlyList<int> pullRequests, string version, Action<string>? step = null, CancellationToken cancel = default) =>
        FindingGroupService.Summary(_service.GroupSaved(_project.Rules, pullRequests, new ReviewRunOptions(), version, step, cancel));

    /// <summary>What stays when no rule has to run on the pull request, else null.</summary>
    private MissingRules? Unchanged(PullRequestInfo pr, ReviewSelection selection, bool automatic)
    {
        var saved = SavedReview(pr.Id);
        return ReviewSchedule.IsCurrent(saved, pr) && ReviewSchedule.Missing(saved, pr, Selected(selection), automatic) is { Rules.Count: 0 } none ? none : null;
    }

    /// <summary>Pushes the usage records of this project's rule repository into its branch <c>yaar-stats</c>, as
    /// <c>yaar stats collect</c> does; called once at the end of a review run (change add-direct-push, design D1). Never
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
    /// <c>yaar-stats</c>, and YAAR comments already on the pull request.</summary>
    public IReadOnlyList<QueueItem> Findings(IEnumerable<int> pullRequests)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        Sync();
        var items = new List<QueueItem>();
        foreach (var id in pullRequests.Distinct())
        {
            if (SavedReview(id) is { } review)
            {
                items.AddRange(_decisions.Items(review));
            }
        }

        return [.. items
            .OrderBy(i => i.Finding.Severity)
            .ThenByDescending(i => i.Finding.Level, StringComparer.Ordinal)
            .ThenBy(i => i.Review.PullRequest)
            .ThenBy(i => i.Finding.Number)];
    }

    private WikiAddress? _wiki;

    /// <summary>Where the wiki pages of the rules are (change show-wiki-link-in-findings): from <c>yaar.json</c>, else asked
    /// from Azure DevOps. An address is kept, a missing one is looked for again.</summary>
    public WikiAddress Wiki() => _wiki is { Settings.PageUrl: not null } known ? known : _wiki = RuleDocsService.FindWiki(_environment, _project.Rules);

    /// <summary>The items with the wiki page of their rule at the address of <see cref="Wiki"/>.</summary>
    public IReadOnlyList<QueueItem> Linked(IReadOnlyList<QueueItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var all = items.SelectMany(i => i.All).ToList();
        var links = new Queue<ReviewFinding>(ReviewService.WikiLinks([.. all.Select(i => i.Finding)], _project.Rules, Wiki().Settings));
        return [.. items.Select(item => item with { Finding = links.Dequeue(), Others = [.. item.Others.Select(o => o with { Finding = links.Dequeue() })] })];
    }

    /// <summary>Decides on a finding through <see cref="FindingDecisions"/>, the workflow of every client, and shares the
    /// decision in the background (change add-shared-triage). Returns what happened, for the user.</summary>
    public string Decide(QueueItem item, TriageDecision decision, string? reason)
    {
        var outcome = _decisions.Decide(item, decision, reason);
        ShareInBackground();
        return outcome.Text;
    }

    /// <summary>The lines a shared decision may be off, from <c>triage.lineTolerance</c>.</summary>
    private int Tolerance() => FindingDecisions.ToleranceOf(_project.Rules);

    /// <summary>The person who decides, asked once (<see cref="ReviewService.Person"/>).</summary>
    public SignedInUser Me() => _me ??= _service.Person();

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

    /// <summary>Decisions made on this computer that are not on the branch <c>yaar-stats</c> yet; 0 when decisions are not
    /// shared at all.</summary>
    public int NotShared()
    {
        if (_sharing.Remote() is null)
        {
            return 0;
        }

        return TriageStore.PullRequests(Reviews, _project.Repository)
            .Sum(pr => TriageStore.Load(Reviews, _project.Repository, pr).Count(e => !e.Shared));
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
            if (TriageStore.Load(Reviews, _project.Repository, pr).All(e => e.Shared))
            {
                continue;
            }

            var me = Me();
            List<TriageEntry> pending = [.. TriageStore.Update(Reviews, _project.Repository, pr, entries =>
                [.. entries.Select(e => e.Shared ? e : e with { Id = e.Id ?? TriageRecord.NewId(), By = e.By ?? me.Name, ById = e.ById ?? me.Id })])
                .Where(e => !e.Shared)];

            _sharing.Push(remote, [.. pending.Select(e => TriageRecord.From(_project.Repository, pr, e))]);
            var pushed = pending.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            TriageStore.Update(Reviews, _project.Repository, pr, now =>
                [.. now.Select(e => e.Id is not null && pushed.Contains(e.Id) ? e with { Shared = true } : e)]);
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
        return Reviewer.Comment(item.Finding, item.Review.RulesCommit, [.. item.Others.Select(o => o.Finding)]);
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
    public IReadOnlyList<(ReviewResult Review, DateTimeOffset Saved)> SavedReviews() => ReviewStore.Latest(Reviews, _project.Repository);

    /// <summary>The decisions on a pull request: those made on this computer and those of the team on the branch
    /// <c>yaar-stats</c> (read by <see cref="Sync"/>); per finding and commit only the newest of each person, line for
    /// line, so a report does not count a decision twice.</summary>
    public IReadOnlyList<TriageEntry> Decisions(int pullRequest)
    {
        var local = TriageStore.Load(Reviews, _project.Repository, pullRequest);

        List<TriageEntry> shared;
        lock (_sharedGate)
        {
            shared = _shared.TryGetValue(pullRequest, out var list) ? list : [];
        }

        return TriageMatch.Merge(local, shared);
    }

    /// <summary>A problem the rule did not find becomes a bad case of the pull request, with <paramref name="comment"/>,
    /// what the rule missed.</summary>
    public string Missed(int pullRequest, string ruleId, string file, int? line, string? comment = null) =>
        _service.Missed(_project.Rules, pullRequest, ruleId, file, line, comment).Name;

    /// <summary>The pull request in the Azure DevOps web page; with <paramref name="file"/> its changes at that file.</summary>
    public string Url(int pullRequest, string? file = null) =>
        UrlOf(_project.Repository, pullRequest)
        + (file is null ? "" : "?_a=files&path=" + Uri.EscapeDataString("/" + file.TrimStart('/')));

    /// <summary>The page of a pull request in the browser, for clients that have only the address of its repository.</summary>
    public static string UrlOf(string repository, int pullRequest)
    {
        ArgumentNullException.ThrowIfNull(repository);
        return repository.TrimEnd('/') + "/pullrequest/" + pullRequest.ToString(CultureInfo.InvariantCulture);
    }

    public void Dispose() => _service.Dispose();
}

/// <summary>The rules of a review with one outcome: "With findings", "Failed", "Nothing found" or "No matching file".</summary>
public sealed record RuleGroup(string Name, IReadOnlyList<RuleInReview> Rules);

/// <summary>A rule of a review; <paramref name="Detail"/> is "2 findings" for a rule with findings, and says
/// when the reading limit was reached; else empty.</summary>
public sealed record RuleInReview(string RuleId, string Detail);
