using System.Globalization;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Review;
using Yaar.Core.Stats;

namespace Yaar.Application;

/// <summary>Which rules a review runs: one rule, a set, or the rules in review filtered by category and status.</summary>
public sealed record ReviewSelection(string? RuleId = null, string? Set = null, string? Category = null, RuleStatus? Status = null)
{
    /// <summary>Text of the selection as saved with the review and shown in the overview.</summary>
    public string Describe() => Reviewer.Describe(RuleId, Set, Category, Status);
}

/// <summary>A review ready to run: the pull request and the selected rules.</summary>
public sealed record ReviewPlan(string Root, RuleSet Loaded, IReadOnlyList<Rule> Rules, PullRequestInfo PullRequest, ReviewSelection Selection);

/// <summary>Model settings, cache, parallel calls and statistics folder of a review run.</summary>
public sealed record ReviewRunOptions(string? ModelsFile = null, string? Cache = null, int Parallel = 4, string? StatsFolder = null);

/// <summary>What happened to the usage record of a review (change add-rule-usage-stats).</summary>
public enum UsageRecording
{
    /// <summary>Single-rule run (rule improvement): recorded for the cost only, not for the usage statistics.</summary>
    NotCounted,

    /// <summary>Statistics switched off in <c>yaar.json</c>: recorded for the cost only.</summary>
    SwitchedOff,

    /// <summary>The rule folder has no remote: recorded, but the cost is counted on this computer only.</summary>
    NoRemote,
    Recorded,
    Failed,
}

/// <summary>A saved review: its file and the usage record's fate; <paramref name="UsageProblem"/> when it failed.</summary>
public sealed record ReviewSaved(string File, UsageRecording Usage, string? UsageProblem)
{
    /// <summary>The saved review: this run and the kept results of the same commit (change rerun-missing-rules).</summary>
    public required ReviewResult Review { get; init; }

    /// <summary>The model calls that grouped the findings this time; null when no model was asked (change add-finding-groups).</summary>
    public GroupingRun? Grouping { get; init; }
}

/// <summary>A test case made from a review: its rule, its name and its file below the rule folder.</summary>
public sealed record AddedCase(string RuleId, string Name, string File);

/// <summary>An overview: what the client prints, and the file of the same overview as an HTML page (null with
/// <paramref name="PageProblem"/> when it could not be written).</summary>
public sealed record OverviewResult(OverviewView View, string? Page, string? PageProblem);

/// <summary>One line of code shown with a finding.</summary>
public sealed record ExcerptLine(int Number, string Text, bool Marked);

/// <summary>Result of the pull request check in the pipeline (change add-pipeline): the review, the findings posted now,
/// those already commented in an earlier run, and those at or above the gate's severity.</summary>
public sealed record GateResult(ReviewResult Review, IReadOnlyList<ReviewFinding> Posted, IReadOnlyList<ReviewFinding> AlreadyCommented,
    IReadOnlyList<ReviewFinding> Failing, Severity? FailAt)
{
    /// <summary>True when a finding is at or above <see cref="FailAt"/>: the build fails.</summary>
    public bool Failed => Failing.Count > 0;
}

/// <summary>A finding with the code around its line. <paramref name="NotInPullRequest"/> when its file is not in the pull
/// request; no lines when the finding names no file.</summary>
public sealed record FindingExcerpt(ReviewFinding Finding, bool NotInPullRequest, IReadOnlyList<ExcerptLine> Lines);

/// <summary>Local review of the pull requests of one repository (changes add-local-review, add-rule-improvement,
/// add-review-batch-skill). Dispose it to close the Azure DevOps connection.</summary>
public sealed class ReviewService : IDisposable
{
    private readonly YaarEnvironment _environment;
    private readonly AzureConnection _azure;
    private readonly AzureDevOpsHost _host;
    private readonly string _repository;

    /// <summary>Connects to the Azure DevOps repository of <paramref name="repositoryUrl"/>.</summary>
    /// <param name="repositoryUrl">The Azure DevOps repository; a URL that is none throws <see cref="ArgumentException"/>.</param>
    /// <param name="reviewsFolder">Where reviews are saved; null takes <c>YAAR_REVIEWS</c> or the default folder.</param>
    public ReviewService(YaarEnvironment environment, string repositoryUrl, string? apiVersion = null, string? reviewsFolder = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(repositoryUrl);
        _environment = environment;
        _repository = repositoryUrl;
        _azure = environment.ConnectAzure(apiVersion);
        try
        {
            _host = _azure.Host(repositoryUrl);
            Reviews = ReviewStore.ResolveFolder(reviewsFolder, environment.Variables);
        }
        catch
        {
            _azure.Dispose();
            throw;
        }
    }

    /// <summary>Folder of the saved reviews.</summary>
    public string Reviews { get; }

    /// <summary>Open pull requests, optionally only those into <paramref name="targetBranch"/>.</summary>
    public IReadOnlyList<PullRequestInfo> OpenPullRequests(string? targetBranch) =>
        _host.ListActiveAsync(targetBranch).GetAwaiter().GetResult();

    /// <summary>Pull requests completed since <paramref name="since"/> (change add-manager-reporting).</summary>
    public IReadOnlyList<CompletedPullRequest> CompletedPullRequests(string? targetBranch, DateTimeOffset since) =>
        _host.ListCompletedAsync(targetBranch, since).GetAwaiter().GetResult();

    /// <summary>The comment threads of a pull request.</summary>
    public IReadOnlyList<PullRequestThread> Threads(int pullRequest) =>
        _host.ThreadsAsync(pullRequest).GetAwaiter().GetResult();

    /// <summary>Answers a comment thread and closes it (change add-shared-triage, "Changing a decision").</summary>
    public void Withdraw(int pullRequest, int threadId, string reply) => _host.CloseThreadAsync(pullRequest, threadId, reply).GetAwaiter().GetResult();

    /// <summary>The person signed in to Azure DevOps (change add-shared-triage, design D6); null when the server names none.</summary>
    public SignedInUser? CurrentUser() => _host.CurrentUserAsync().GetAwaiter().GetResult();

    /// <summary>The person who decides on findings: the one signed in to Azure DevOps, or the user of this computer when the
    /// server names none (change add-shared-triage, design D6).</summary>
    public SignedInUser Person()
    {
        try
        {
            return CurrentUser() ?? new SignedInUser(System.Environment.UserName, null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or TaskCanceledException)
        {
            // The name of the computer's user is enough to show who decided.
            return new SignedInUser(System.Environment.UserName, null);
        }
    }

    /// <summary>The decisions on findings as the command line makes them (change unify-finding-decisions): kept in the file next
    /// to the saved review, like those of the manager on this computer.</summary>
    public FindingDecisions Decisions(string? rulesRoot = null)
    {
        SignedInUser? me = null;
        return new FindingDecisions(this, new LocalTriageStore(Reviews, _repository), rulesRoot, () => me ??= Person());
    }

    /// <summary>Loads the rules, selects them and reads the pull request.</summary>
    public ReviewPlan Plan(string root, int pullRequest, ReviewSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var loaded = RuleLoader.Load(root);
        var rules = Reviewer.Select(loaded.Rules, selection.RuleId, selection.Set, selection.Category, selection.Status);
        var pr = _host.GetAsync(pullRequest).GetAwaiter().GetResult();
        return new ReviewPlan(root, loaded, rules, pr, selection);
    }

    /// <summary>Runs the selected rules on the changes of the pull request. Nothing is saved or posted. <paramref name="progress"/>
    /// gets the steps; <paramref name="cancel"/> stops the model calls.</summary>
    public ReviewResult Run(ReviewPlan plan, ReviewRunOptions options, IProgress<ReviewProgress>? progress = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(options);
        using var access = _environment.OpenModels(options.ModelsFile);
        var catalog = access.Catalog();
        var git = _environment.Git;
        var cache = _environment.OpenCache(options.Cache);
        var rulesCommit = git.Run(plan.Root, "rev-parse", "HEAD") is { Succeeded: true } head ? head.Output : null;
        var result = new Reviewer(access.Gateway(), cache, git)
            .ReviewAsync(_repository, plan.PullRequest, plan.Rules, catalog.Require, rulesCommit, options.Parallel, progress, cancel).GetAwaiter().GetResult();
        // Each finding links the wiki page of its rule when yaar.json has wiki.pageUrl (decision 46).
        var wiki = plan.Loaded.Config.Wiki;
        var findings = result.Findings
            .Select(f => plan.Rules.FirstOrDefault(r => r.Id == f.RuleId) is { } rule ? f with { RuleUrl = wiki.UrlOf(rule) } : f)
            .ToList();
        return result with { Findings = findings, Selection = plan.Selection.Describe() };
    }

    /// <summary>Saves the review, joined with the results of the same commit that are there (change rerun-missing-rules), and
    /// records the cost of the calls of this run in the local outbox (change fix-costs-count-every-call):
    /// a review over several rules for the usage statistics too, a single-rule run and a review with statistics switched
    /// off for the cost only; without a remote the record stays on this computer. <paramref name="version"/> is the
    /// client's version for the usage record.</summary>
    public ReviewSaved Save(ReviewPlan plan, ReviewResult result, ReviewRunOptions options, string version)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(options);
        var before = Saved(result.PullRequest);
        var (merged, grouping) = Grouped(before, ReviewMerge.Merge(before, result, plan.Loaded.Rules), plan.Loaded.Config, options.ModelsFile);
        var file = ReviewStore.Save(Reviews, merged);
        // Single-rule runs (rule development and improvement) would distort the usage statistics, but they cost money.
        var (kind, usage) = plan.Selection.RuleId is not null ? (UsageRecord.RuleTestKind, UsageRecording.NotCounted)
            : !plan.Loaded.Config.Stats.Enabled ? (UsageRecord.CostOnlyKind, UsageRecording.SwitchedOff)
            : (UsageRecord.ReviewKind, UsageRecording.Recorded);
        var remote = _environment.Git.Run(plan.Root, "remote", "get-url", "origin");
        var hasRemote = remote.Succeeded && remote.Output.Length > 0;
        var repository = hasRemote ? remote.Output : UsageRecord.LocalPrefix + Path.GetFullPath(plan.Root);
        if (!hasRemote && usage != UsageRecording.NotCounted)
        {
            usage = UsageRecording.NoRemote;
        }

        var folder = UsageOutbox.ResolveFolder(options.StatsFolder, _environment.Variables);
        try
        {
            var statuses = plan.Rules.DistinctBy(r => r.Id, StringComparer.Ordinal).ToDictionary(r => r.Id, r => r.Status.ToString().ToLowerInvariant(), StringComparer.Ordinal);
            var record = UsageRecord.From(result, repository, pipeline: !string.IsNullOrEmpty(_environment.Variables("TF_BUILD")),
                version, DateTimeOffset.UtcNow, kind, id => statuses.GetValueOrDefault(id), grouping);
            new UsageOutbox(folder).Write(record);
            return new ReviewSaved(file, usage, null) { Review = merged, Grouping = grouping };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new ReviewSaved(file, UsageRecording.Failed, $"({folder}): {ex.Message}") { Review = merged, Grouping = grouping };
        }
    }

    /// <summary>The merged review with its groups (change add-finding-groups, D7): with the same findings as before the groups stay and
    /// nothing is asked; the cost of earlier grouping calls stays in the review either way.</summary>
    private (ReviewResult Review, GroupingRun? Run) Grouped(ReviewResult? before, ReviewResult merged, YaarConfig config, string? modelsFile)
    {
        var same = before is not null && before.SourceCommit.Equals(merged.SourceCommit, StringComparison.OrdinalIgnoreCase) ? before : null;
        if (same?.Grouping is { } earlier && same.Runs is not null)
        {
            // ReviewMerge adds up the calls of the rules only.
            merged = merged with { Grouping = earlier, CostUsd = merged.CostUsd + earlier.CostUsd };
        }

        return same?.Groups is { } groups && same.Grouping?.Problem is null && config.Grouping.Enabled && FindingGroups.SameFindings(same, merged)
            ? (merged with { Groups = groups }, null)
            : new FindingGroupService(_environment).Group(merged, config, modelsFile);
    }

    /// <summary>The saved reviews (of <paramref name="pullRequests"/>, or all) whose findings are not grouped yet, and what grouping them
    /// costs (change add-finding-groups, D13); none when grouping is switched off.</summary>
    public (IReadOnlyList<int> PullRequests, CostEstimate Cost) Ungrouped(string root, IReadOnlyList<int>? pullRequests, string? modelsFile = null)
    {
        var config = RuleConfigFile.Load(root);
        IEnumerable<ReviewResult> saved = !config.Grouping.Enabled ? []
            : pullRequests is null ? ReviewStore.Latest(Reviews, _repository).Select(r => r.Review).OrderBy(r => r.PullRequest)
            : pullRequests.Distinct().Select(Saved).OfType<ReviewResult>();
        var reviews = saved.Where(CanGroup).ToList();
        return ([.. reviews.Select(r => r.PullRequest)], new FindingGroupService(_environment).Estimate(reviews, config, modelsFile));
    }

    /// <summary>Groups the findings of several saved reviews one after the other; a review without anything to group is left out.</summary>
    public IReadOnlyList<ReviewResult> GroupSaved(string root, IReadOnlyList<int> pullRequests, ReviewRunOptions options, string version, Action<string>? step = null,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        var done = new List<ReviewResult>();
        foreach (var (id, index) in pullRequests.Select((p, i) => (p, i)))
        {
            cancel.ThrowIfCancellationRequested();
            step?.Invoke(string.Create(CultureInfo.InvariantCulture, $"#{id} · {index + 1} of {pullRequests.Count}"));
            if (GroupSaved(root, id, options, version, cancel) is { } review)
            {
                done.Add(review);
            }
        }

        return done;
    }

    /// <summary>Groups the findings of a saved review without running a rule (change add-finding-groups, D13) and records the cost.
    /// Null when there is nothing to do: no review, grouped already, or grouping switched off.</summary>
    public ReviewResult? GroupSaved(string root, int pullRequest, ReviewRunOptions options, string version, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var config = RuleConfigFile.Load(root);
        if (Saved(pullRequest) is not { } saved || !CanGroup(saved) || !config.Grouping.Enabled)
        {
            return null;
        }

        var (review, run) = new FindingGroupService(_environment).Group(saved, config, options.ModelsFile, cancel);
        ReviewStore.Save(Reviews, review);
        if (run is { Calls: > 0 })
        {
            var remote = _environment.Git.Run(root, "remote", "get-url", "origin");
            var repository = remote.Succeeded && remote.Output.Length > 0 ? remote.Output : UsageRecord.LocalPrefix + Path.GetFullPath(root);
            new UsageOutbox(UsageOutbox.ResolveFolder(options.StatsFolder, _environment.Variables)).Write(UsageRecord.From(review with { Runs = [], Seconds = null }, repository,
                pipeline: !string.IsNullOrEmpty(_environment.Variables("TF_BUILD")), version, DateTimeOffset.UtcNow, UsageRecord.CostOnlyKind, grouping: run));
        }

        return review;
    }

    /// <summary>Whether grouping a saved review can change anything: it was not grouped, or the model failed, and it has several findings.</summary>
    public static bool CanGroup(ReviewResult review)
    {
        ArgumentNullException.ThrowIfNull(review);
        return review.Findings.Count > 1 && (review.Groups is null || review.Grouping?.Problem is not null);
    }

    /// <summary>Matrix of the saved reviews of the pull requests, one table per rule category, no model call (changes
    /// add-review-batch-skill and change-overview-by-category), and the same overview as an HTML page next to the saved
    /// reviews. Keeps a snapshot so the next overview shows what is new.</summary>
    public OverviewResult Overview(string root, IReadOnlyList<int> pullRequests, bool all, bool wide = false)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        var saved = pullRequests.Select(id => (PullRequest: id,
            Review: File.Exists(ReviewStore.PathOf(Reviews, _repository, id)) ? ReviewStore.Load(Reviews, _repository, id) : null)).ToList();
        var rules = RuleLoader.Load(root).Rules.ToDictionary(r => r.Id, r => new OverviewRule(r.Title, r.Category, r.Status), StringComparer.Ordinal);
        var selection = string.Join(" | ", saved.Select(s => s.Review?.Selection).OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        var previous = OverviewStore.Load(Reviews, _repository, selection);
        var name = AzureDevOpsRepo.Parse(_repository).Repository;
        var now = DateTimeOffset.Now;
        var (view, snapshot) = ReviewOverview.Build(name, saved, rules, previous, all, now, wide);
        string? page = null;
        string? problem = null;
        try
        {
            page = OverviewStore.SavePage(Reviews, _repository, ReviewOverview.Page(name, saved, rules, previous, now));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The tables are the result; the page is the comfortable view of it.
            problem = ex.Message;
        }

        OverviewStore.Save(Reviews, _repository, selection, snapshot);
        return new OverviewResult(view, page, problem);
    }

    /// <summary>Page of the last overview of this repository, or null when there is none.</summary>
    public string? LastPage() =>
        Path.GetFullPath(OverviewStore.PagePathOf(Reviews, _repository)) is var file && File.Exists(file) ? file : null;

    /// <summary>Opens the page of an overview in the default browser; false when this computer cannot (no Windows, no
    /// program for HTML files), then the client shows the file.</summary>
    public static bool OpenPage(string page)
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(page) || !page.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            using var browser = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>The saved review of the pull request; throws when there is none.</summary>
    public ReviewResult Load(int pullRequest) => ReviewStore.Load(Reviews, _repository, pullRequest);

    /// <summary>The saved review of the pull request, or null; a damaged file counts as none, the next review writes it again.</summary>
    public ReviewResult? Saved(int pullRequest)
    {
        try
        {
            return File.Exists(ReviewStore.PathOf(Reviews, _repository, pullRequest)) ? Load(pullRequest) : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>The findings with the given numbers; an unknown number throws <see cref="ArgumentException"/>.</summary>
    public static IReadOnlyList<ReviewFinding> SelectFindings(ReviewResult review, IReadOnlyList<string> numbers)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(numbers);
        return numbers.Select(text =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && review.Findings.FirstOrDefault(f => f.Number == number) is { } finding
                ? finding
                : throw new ArgumentException($"finding '{text}' is not in the review")).ToList();
    }

    /// <summary>The code around each finding's line from the source commit, read single files from the repository cache;
    /// posts nothing.</summary>
    public IReadOnlyList<FindingExcerpt> Excerpts(ReviewResult review, IReadOnlyList<ReviewFinding> findings, int context, string? cache)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(findings);
        if (findings.Count == 0)
        {
            return [];
        }

        var git = _environment.Git;
        var repoCache = _environment.OpenCache(cache);
        repoCache.EnsureCommit(review.CloneUrl, review.SourceRef, review.SourceCommit);
        var files = new CommitFiles(git, repoCache.ClonePath(review.CloneUrl), review.SourceCommit);
        var excerpts = new List<FindingExcerpt>();
        foreach (var finding in findings)
        {
            if (finding.File is null)
            {
                excerpts.Add(new FindingExcerpt(finding, false, []));
                continue;
            }

            string? text;
            try
            {
                text = files.Read(finding.File);
            }
            catch (ArgumentException)
            {
                text = null;
            }

            if (text is null)
            {
                excerpts.Add(new FindingExcerpt(finding, true, []));
                continue;
            }

            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            if (lines.Length > 0 && lines[^1].Length == 0)
            {
                lines = lines[..^1];
            }

            int? line = finding.Line is { } l && l >= 1 && l <= lines.Length ? l : null;
            if (line is null && finding.Code is { Length: > 0 } quote && DrawioPng.IsPicture(finding.File))
            {
                // A finding in a diagram has no line of the file, but its quote stands in the description.
                line = Array.FindIndex(lines, t => t.Trim() == quote) is >= 0 and var index ? index + 1 : null;
            }

            var from = line is { } at ? Math.Max(1, at - context) : 1;
            var to = line is { } end ? Math.Min(lines.Length, end + context) : Math.Min(lines.Length, (2 * context) + 1);
            var shown = new List<ExcerptLine>();
            for (var i = from; i <= to; i++)
            {
                shown.Add(new ExcerptLine(i, lines[i - 1], i == line));
            }

            excerpts.Add(new FindingExcerpt(finding, false, shown));
        }

        return excerpts;
    }

    /// <summary>Adds the wiki link of the rule (decision 46) to findings that have none, from <c>wiki.pageUrl</c> of the
    /// rule folder as it is now: a review saved before the wiki was published then links it too (owner test 19.12.2026).
    /// With <paramref name="address"/> every finding gets the link of that address. Without rule folder or link template the
    /// findings stay as they are.</summary>
    public static IReadOnlyList<ReviewFinding> WikiLinks(IReadOnlyList<ReviewFinding> findings, string? rulesRoot, WikiSettings? address = null)
    {
        ArgumentNullException.ThrowIfNull(findings);
        if (rulesRoot is null || !Directory.Exists(rulesRoot) || (address is null && findings.All(f => f.RuleUrl is not null)))
        {
            return findings;
        }

        var loaded = RuleLoader.Load(rulesRoot);
        var wiki = address ?? loaded.Config.Wiki;
        if (wiki.PageUrl is null)
        {
            return findings;
        }

        return [.. findings.Select(f => (address is not null || f.RuleUrl is null) && loaded.Rules.FirstOrDefault(r => r.Id == f.RuleId) is { } rule
            ? f with { RuleUrl = wiki.UrlOf(rule) }
            : f)];
    }

    /// <summary>Posts a finding of <paramref name="review"/>, with the places of <paramref name="others"/>, as one comment on the pull request under the user's account, after
    /// checking that the pull request did not change since the review. Only <see cref="FindingDecisions"/> calls it, after it
    /// looked at the comments that are there. <paramref name="posted"/> is told after the comment.</summary>
    internal void Post(ReviewResult review, ReviewFinding finding, IReadOnlyList<ReviewFinding> others, Action<ReviewFinding> posted, string? rulesRoot, WikiSettings? address)
    {
        var linked = WikiLinks([finding, .. others], rulesRoot, address);
        var pr = _host.GetAsync(review.PullRequest).GetAwaiter().GetResult();
        if (!ReviewSchedule.IsCurrent(review, pr))
        {
            throw new InvalidOperationException($"pull request changed since the review (now {pr.SourceCommit[..12]}); run yaar review run again");
        }

        _host.PostCommentAsync(review.PullRequest, finding.File, finding.Line, Reviewer.Comment(linked[0], review.RulesCommit, [.. linked.Skip(1)])).GetAwaiter().GetResult();
        posted(finding);
    }

    /// <summary>The pull request check of the pipeline (change add-pipeline, concept: only released, comments directly, build
    /// red on critical and major): runs the released rules, saves the review, posts each finding that is not commented
    /// yet (same first line, file and line in an existing thread) and tells which findings are at or above
    /// <paramref name="failAt"/> (null: none fails).</summary>
    public GateResult Gate(string root, int pullRequest, string? category, Severity? failAt, bool comment, ReviewRunOptions options, string version,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var plan = Plan(root, pullRequest, new ReviewSelection(Category: category, Status: RuleStatus.Released));
        var result = Run(plan, options, cancel: cancel);
        var review = Save(plan, result, options, version).Review;
        // Of the saved review, joined with other results of the commit, only what this check ran.
        var ran = plan.Rules.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        var entries = FindingGroups.Fold<TriageDecision>(review, _ => null).Where(e => e.Finding.Status == RuleStatus.Released && ran.Contains(e.Finding.RuleId)).ToList();
        var posted = new List<ReviewFinding>();
        var already = new List<ReviewFinding>();
        if (comment && result.Findings.Count > 0)
        {
            var existing = Threads(pullRequest)
                .Select(t => (First: FirstLine(t.FirstComment), t.File, t.Line))
                .ToHashSet();
            foreach (var (finding, others, _) in entries)
            {
                var text = Reviewer.Comment(finding, result.RulesCommit, others);
                if (existing.Contains((FirstLine(text), finding.File?.Replace('\\', '/').TrimStart('/'), finding.Line)))
                {
                    already.Add(finding);
                    continue;
                }

                _host.PostCommentAsync(pullRequest, finding.File, finding.Line, text, cancel).GetAwaiter().GetResult();
                posted.Add(finding);
            }
        }

        var failing = failAt is { } at ? result.Findings.Where(f => f.Severity <= at).ToList() : [];
        return new GateResult(result, posted, already, failing, failAt);
    }

    private static string FirstLine(string text) => text.Split('\n', 2)[0].Trim();

    /// <summary>Wrong findings become good cases of their rules, each with what the rule reported and
    /// <paramref name="reason"/>, why that is wrong (change explain-false-positives).</summary>
    public IReadOnlyList<AddedCase> FalsePositive(string root, int pullRequest, IReadOnlyList<string> numbers, string? reason = null)
    {
        var review = Load(pullRequest);
        return [.. SelectFindings(review, numbers).Select(finding => FalsePositive(root, review, finding, reason))];
    }

    /// <summary>One wrong finding of <paramref name="review"/> as a good case of its rule.</summary>
    internal static AddedCase FalsePositive(string root, ReviewResult review, ReviewFinding finding, string? reason)
    {
        if (finding.File is null)
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"finding {finding.Number} names no file; it cannot become a test case"));
        }

        var name = string.Create(CultureInfo.InvariantCulture, $"good: false positive in pull request {review.PullRequest} {finding.File}:{finding.Line}");
        return new AddedCase(finding.RuleId, name, AddCase.AddFeedback(root, finding.RuleId, name, Expectation.Clean,
            new PullRequestRef(review.CloneUrl, review.SourceRef, review.BaseCommit, review.SourceCommit), review.PullRequest, finding.File, null, finding.Message, reason));
    }

    /// <summary>A problem the rule did not find becomes a bad case of the pull request; <paramref name="comment"/>, what the
    /// rule missed, goes into the case like the comment on a false positive, without the name of the person (change
    /// change-finding-decision-area, D4).</summary>
    public AddedCase Missed(string root, int pullRequest, string ruleId, string file, int? line, string? comment = null)
    {
        var review = Load(pullRequest);
        if (!RuleLoader.Load(root).Rules.Any(r => r.Id == ruleId))
        {
            throw new ArgumentException($"rule {ruleId} is not in {root}");
        }

        var at = line is { } number ? ":" + number.ToString(CultureInfo.InvariantCulture) : "";
        var name = string.Create(CultureInfo.InvariantCulture, $"bad: missed in pull request {pullRequest} {file}{at}");
        return new AddedCase(ruleId, name, AddCase.AddFeedback(root, ruleId, name, Expectation.Finding,
            new PullRequestRef(review.CloneUrl, review.SourceRef, review.BaseCommit, review.SourceCommit), pullRequest, file, line, null, string.IsNullOrWhiteSpace(comment) ? null : comment));
    }

    public void Dispose() => _azure.Dispose();
}
