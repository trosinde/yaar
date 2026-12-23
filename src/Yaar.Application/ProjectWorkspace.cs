using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Yaar.Core;
using Yaar.Core.Cache;
using Yaar.Core.Gym;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>One project of YAAR Web as the workflows need it: its folder, its repositories, its own token and API key
/// (change add-web-review). Nothing comes from the process environment.</summary>
public sealed record WorkspaceSettings(
    string Name, string Folder, IReadOnlyList<string> CodeRepositories, string RulesRepository, string RulesBranch,
    Uri? ModelEndpoint, string Token, string ApiKey);

/// <summary>A pull request of one code repository of the project.</summary>
public sealed record WorkspacePullRequest(string Repository, PullRequestInfo PullRequest);

/// <summary>A saved review of one pull request: when, which commit, how many findings by severity, and how many of them are
/// decided.</summary>
public sealed record SavedReviewInfo(string Repository, int PullRequest, string Title, string? Author, string SourceCommit,
    DateTimeOffset Saved, int Critical, int Major, int Minor, IReadOnlyList<string> Errors, int Decided = 0)
{
    /// <summary>What a person decides: findings with one cause count once (change add-finding-groups).</summary>
    public int Findings => Critical + Major + Minor;

    /// <summary>Its findings are not grouped yet.</summary>
    public bool CanGroup { get; init; }
}

/// <summary>What "Commit and push" did (change fix-web-rule-publish).</summary>
/// <param name="Text">For the admin: "Pushed: …", or what the pull request waits for.</param>
public sealed record RulesPublished(string Text, bool Done);

/// <summary>Result of one review run in the workspace.</summary>
/// <param name="Saved">Null when every rule had a result for the commit and nothing ran (change rerun-missing-rules).</param>
public sealed record WorkspaceReview(ReviewResult Result, ReviewSaved? Saved)
{
    /// <summary>" · 3 rules run, 38 kept", or empty.</summary>
    public string Note { get; init; } = "";
}

/// <summary>The workflows of one project of YAAR Web (change add-web-review, decision 43): rule folder, open pull requests,
/// review, saved reviews, posting, false positives. Builds its own <see cref="YaarEnvironment"/> with the project's
/// secrets, so several projects run side by side in one process.</summary>
public sealed class ProjectWorkspace
{
    /// <summary>One git change at a time per rule folder: the pages and the jobs of the server share it.</summary>
    private static readonly ConcurrentDictionary<string, Lock> RulesGates = new(StringComparer.Ordinal);

    private Lock RulesGate => RulesGates.GetOrAdd(Path.GetFullPath(RulesFolder), _ => new Lock());

    private readonly WorkspaceSettings _settings;
    private readonly YaarEnvironment _environment;

    /// <summary>The workspace of one project; creates its folder.</summary>
    /// <param name="settings">Project, folder and secrets.</param>
    /// <param name="handler">HTTP handler for tests; null uses the network.</param>
    /// <param name="cancel">Stops git when the job is stopped.</param>
    public ProjectWorkspace(WorkspaceSettings settings, HttpMessageHandler? handler = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        Directory.CreateDirectory(settings.Folder);
        var variables = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [AzureDevOpsHost.TokenVariable] = settings.Token.Length > 0 ? settings.Token : null,
            ["YAAR_API_KEY"] = settings.ApiKey,
            ["YAAR_MODELS"] = ModelsFile,
            ["YAAR_CACHE"] = Path.Join(settings.Folder, "cache"),
            ["YAAR_REVIEWS"] = Path.Join(settings.Folder, "reviews"),
            ["YAAR_STATS"] = Path.Join(settings.Folder, "stats"),
            [DiscoveryService.FolderVariable] = Path.Join(settings.Folder, "discovery"),
            [RuleImproveService.FolderVariable] = Path.Join(settings.Folder, "improve"),
            [GitRunner.TimeoutVariable] = Environment.GetEnvironmentVariable(GitRunner.TimeoutVariable),
        };
        var git = new Dictionary<string, string>(GitAccess(settings.Token), StringComparer.Ordinal)
        {
            ["GIT_AUTHOR_NAME"] = "YAAR Web",
            ["GIT_AUTHOR_EMAIL"] = "yaar-web@localhost",
            ["GIT_COMMITTER_NAME"] = "YAAR Web",
            ["GIT_COMMITTER_EMAIL"] = "yaar-web@localhost",
        };
        _environment = new YaarEnvironment(name => variables.GetValueOrDefault(name), null, handler, git, cancel);
    }

    public string Name => _settings.Name;

    public string RulesFolder => Path.Join(_settings.Folder, "rules");

    public string ModelsFile => Path.Join(_settings.Folder, "models.json");

    public string ReviewsFolder => Path.Join(_settings.Folder, "reviews");

    public IReadOnlyList<string> CodeRepositories => _settings.CodeRepositories;

    /// <summary>The access header for git, so clones and fetches use the project's token (empty without one).</summary>
    public static IReadOnlyDictionary<string, string> GitAccess(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return new Dictionary<string, string>();
        }

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes(":" + token));
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_CONFIG_COUNT"] = "1",
            ["GIT_CONFIG_KEY_0"] = "http.extraHeader",
            ["GIT_CONFIG_VALUE_0"] = "Authorization: Basic " + basic,
        };
    }

    /// <summary>Clones the rule repository into the project folder or brings the clone up to date. Releases and test cases that
    /// wait for "Commit and push" stay on top of it; <see cref="RuleConflictException"/> when the branch changed the same
    /// place.</summary>
    public string SyncRules()
    {
        if (string.IsNullOrWhiteSpace(_settings.RulesRepository))
        {
            throw new InvalidOperationException("the project has no rules repository");
        }

        lock (RulesGate)
        {
            File.WriteAllText(FetchMark, "");
            var rules = new RuleRepository(_environment.Git);
            if (Directory.Exists(Path.Join(RulesFolder, ".git")))
            {
                var origin = _environment.Git.Run(RulesFolder, "config", "--get", "remote.origin.url").Output;
                var current = rules.CurrentBranch(RulesFolder);
                if (RuleRepository.SameUrl(origin, _settings.RulesRepository) && (current is null || current == _settings.RulesBranch))
                {
                    return rules.SyncKeepingLocal(RulesFolder, _settings.RulesBranch);
                }
            }

            var prepared = rules.CloneOrReuse(_settings.RulesRepository, _settings.RulesBranch, RulesFolder);
            return prepared == "cloned" ? prepared : rules.SyncKeepingLocal(RulesFolder, _settings.RulesBranch);
        }
    }

    /// <summary>Keeps the repository cache of the project small (change fix-cache-limits), with the limits of the command line: copies not
    /// used for 7 days go, then the least recently used until it is below 10 GB.</summary>
    public PruneResult PruneCache() => new CacheService(_environment).Prune(null, TimeSpan.FromDays(7), 10L * 1024 * 1024 * 1024);

    private const string DeletedPrefix = ".deleted-";

    /// <summary>Deletes the folder of a deleted project: rules, reviews, cache, statistics. It is renamed first, so a new project of the same
    /// name never finds old files; what cannot be deleted yet is left for <see cref="RemoveDeleted"/>.</summary>
    /// <returns>False when the folder could not even be renamed, because it is in use.</returns>
    public static bool Delete(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        if (!Directory.Exists(folder))
        {
            return true;
        }

        Team.Keys.Where(k => k.Rules == Path.Join(folder, "rules")).ToList().ForEach(k => Team.TryRemove(k, out _));
        var parent = Path.GetDirectoryName(Path.GetFullPath(folder))!;
        try
        {
            Directory.Move(folder, Path.Join(parent, DeletedPrefix + Guid.NewGuid().ToString("N")));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        RemoveDeleted(parent);
        return true;
    }

    /// <summary>Removes the folders of deleted projects below <paramref name="projects"/> that were in use when they were deleted. Only
    /// folders <see cref="Delete"/> renamed; a folder without a project is never touched.</summary>
    public static void RemoveDeleted(string projects)
    {
        if (!Directory.Exists(projects))
        {
            return;
        }

        foreach (var folder in Directory.EnumerateDirectories(projects, DeletedPrefix + "*").ToList())
        {
            try
            {
                CacheMaintenance.DeleteFolder(folder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Still in use; the next day tries again.
            }
        }
    }

    /// <summary>Writes the model settings of the project (its endpoint; the key stays in memory).</summary>
    public void WriteModels()
    {
        var endpoint = _settings.ModelEndpoint ?? throw new InvalidOperationException("the project has no model endpoint");
        SetupService.SetEndpoint(ModelsFile, endpoint.AbsoluteUri);
    }

    /// <summary>Open pull requests of every code repository; a repository that fails is reported, the others still count.</summary>
    public (IReadOnlyList<WorkspacePullRequest> PullRequests, IReadOnlyList<string> Problems) OpenPullRequests()
    {
        var list = new List<WorkspacePullRequest>();
        var problems = new List<string>();
        foreach (var repository in _settings.CodeRepositories)
        {
            try
            {
                using var review = new ReviewService(_environment, repository);
                list.AddRange(review.OpenPullRequests(null).Select(pr => new WorkspacePullRequest(repository, pr)));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                problems.Add(Redact($"{repository}: {ex.Message}"));
            }
        }

        return (list.OrderByDescending(p => p.PullRequest.Created).ToList(), problems);
    }

    /// <summary>Reviews one pull request with the active rules (observe and released) that have no valid result for its commit
    /// yet (change rerun-missing-rules) and saves the result. An <paramref name="automatic"/> review gives up on rules that keep
    /// failing.</summary>
    public WorkspaceReview Review(string repository, int pullRequest, string version, IProgress<ReviewProgress>? progress = null, bool automatic = false,
        CancellationToken cancel = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);
        string? conflict = null;
        try
        {
            SyncRules();
        }
        catch (RuleConflictException ex)
        {
            // A conflict waits for an admin; the reviews go on with the rules the server has, and say so.
            conflict = "Reviewed with older rules, because " + ex.Message + ". An admin solves it under Train.";
        }

        WriteModels();
        using var review = new ReviewService(_environment, repository);
        var plan = review.Plan(RulesFolder, pullRequest, new ReviewSelection());
        var before = review.Saved(pullRequest);
        var missing = ReviewSchedule.Missing(before, plan.PullRequest, plan.Rules, automatic);
        if (missing.Rules.Count == 0 && before is not null && ReviewSchedule.IsCurrent(before, plan.PullRequest))
        {
            return new WorkspaceReview(before, null) { Note = " · unchanged, result kept" + missing.GivenUpNote };
        }

        plan = plan with { Rules = missing.Rules };
        var options = new ReviewRunOptions(ModelsFile);
        var result = review.Run(plan, options, progress, cancel);
        if (conflict is not null)
        {
            result = result with { Errors = [.. result.Errors, conflict] };
        }

        var saved = review.Save(plan, result, options, version);
        return new WorkspaceReview(result, saved) { Note = missing.Note };
    }

    /// <summary>The saved review of a pull request, or null when it was never reviewed.</summary>
    public ReviewResult? Load(string repository, int pullRequest) =>
        File.Exists(ReviewStore.PathOf(ReviewsFolder, repository, pullRequest)) ? ReviewStore.Load(ReviewsFolder, repository, pullRequest) : null;

    /// <summary>Every saved review of the project's repositories, newest first. <paramref name="decisions"/> gives the decisions
    /// on a pull request of a repository; without it nothing counts as decided.</summary>
    public IReadOnlyList<SavedReviewInfo> SavedReviews(Func<string, int, IReadOnlyList<TriageEntry>>? decisions = null)
    {
        var list = new List<SavedReviewInfo>();
        var tolerance = FindingDecisions.ToleranceOf(RulesFolder);
        foreach (var repository in _settings.CodeRepositories)
        {
            foreach (var (review, saved) in ReviewStore.Latest(ReviewsFolder, repository))
            {
                var decided = decisions is null ? new Dictionary<int, IReadOnlyList<TriageEntry>>()
                    : TriageMatch.Assign(review.SourceCommit, review.Findings, decisions(repository, review.PullRequest), tolerance);
                // What a person decides counts groups, not findings (change add-finding-groups, D11).
                var entries = FindingGroups.Fold<TriageDecision>(review, n => decided.TryGetValue(n, out var of) ? of.MaxBy(e => e.At)!.Decision : null);
                list.Add(new SavedReviewInfo(repository, review.PullRequest, review.Title, review.Author, review.SourceCommit, saved,
                    entries.Count(e => e.Finding.Severity == Severity.Critical),
                    entries.Count(e => e.Finding.Severity == Severity.Major),
                    entries.Count(e => e.Finding.Severity == Severity.Minor),
                    review.Errors, entries.Count(e => decided.ContainsKey(e.Finding.Number))) { CanGroup = ReviewService.CanGroup(review) });
            }
        }

        return [.. list.OrderByDescending(r => r.Saved)];
    }

    /// <summary>What the team decided, by rule folder and repository, as of the last <see cref="SyncDecisions"/>: pages read it without asking a
    /// server.</summary>
    private static readonly ConcurrentDictionary<(string Rules, string Repository), IReadOnlyDictionary<int, IReadOnlyList<TriageEntry>>> Team = new();

    /// <summary>The decisions of the team on a pull request, made in a manager or on another server (change share-web-decisions).</summary>
    public IReadOnlyList<TriageEntry> TeamDecisions(string repository, int pullRequest) =>
        Team.TryGetValue((RulesFolder, repository), out var known) && known.TryGetValue(pullRequest, out var list) ? list : [];

    /// <summary>Puts <paramref name="own"/> decisions on the branch <c>yaar-stats</c>, in the format of the manager, and reads those of the
    /// team. False when the project does not share them: no rules yet, or <c>triage.shared</c> is false. For the background: it asks the
    /// rule repository.</summary>
    /// <exception cref="InvalidOperationException">The rule repository did not answer or refused; nothing is lost, the caller tries
    /// again.</exception>
    public bool SyncDecisions(string repository, IReadOnlyList<(int PullRequest, TriageEntry Entry)> own)
    {
        ArgumentNullException.ThrowIfNull(own);
        var sharing = new TriageSharing(_environment, RulesFolder);
        if (sharing.Remote() is not { } remote)
        {
            Team.TryRemove((RulesFolder, repository), out _);
            return false;
        }

        if (own.Count > 0)
        {
            sharing.Push(remote, [.. own.Select(o => TriageRecord.From(repository, o.PullRequest, o.Entry))]);
        }

        Team[(RulesFolder, repository)] = sharing.Read(remote, repository)
            .GroupBy(d => d.PullRequest)
            .ToDictionary<IGrouping<int, TriageRecord>, int, IReadOnlyList<TriageEntry>>(g => g.Key, g => [.. g.Select(d => d.ToEntry())]);
        return true;
    }

    /// <summary>The findings of the saved review with what counts for each (<see cref="FindingDecisions.Items"/>), or null when
    /// the pull request was never reviewed. <paramref name="person"/> is the signed-in user of YAAR Web.</summary>
    public IReadOnlyList<QueueItem>? Findings(ReviewResult? review, string repository, ITriageStore store, string person)
    {
        if (review is null)
        {
            return null;
        }

        using var service = new ReviewService(_environment, repository);
        return Decisions(service, store, person).Items(review);
    }

    /// <summary>Decides on a finding through the workflow of every client (change unify-finding-decisions). A posted comment is
    /// written by the project's technical user; the decision belongs to <paramref name="person"/>. Test cases of "wrong" stay in
    /// the local rule folder until an admin pushes them.</summary>
    public DecisionOutcome Decide(string repository, QueueItem item, TriageDecision decision, string? reason, ITriageStore store, string person)
    {
        using var service = new ReviewService(_environment, repository);
        return Decisions(service, store, person).Decide(item, decision, reason);
    }

    private FindingDecisions Decisions(ReviewService service, ITriageStore store, string person) =>
        new(service, store, Directory.Exists(RulesFolder) ? RulesFolder : null, () => new SignedInUser(person, null));

    /// <summary>The finding a number meant in the review of a commit, with its occurrence at its place, or null when that review
    /// is gone or its number now names another rule: for decisions stored by number before change
    /// unify-finding-decisions.</summary>
    public (ReviewFinding Finding, int Occurrence)? FindingOf(string repository, int pullRequest, string sourceCommit, int number, string ruleId)
    {
        var review = ReviewStore.History(ReviewsFolder, repository, pullRequest)
            .FirstOrDefault(r => r.SourceCommit.Equals(sourceCommit, StringComparison.OrdinalIgnoreCase));
        if (review is null)
        {
            return null;
        }

        return review.Findings.FirstOrDefault(f => f.Number == number && f.RuleId == ruleId) is { } finding
            ? (finding, TriageMatch.OccurrenceOf(review.Findings, finding))
            : null;
    }

    /// <summary>True when a rule has no valid result for the current commit of the pull request (change rerun-missing-rules): the
    /// scheduled run reviews it. Uses the rules the server has; <see cref="RefreshRules"/> brings them up to date.</summary>
    public bool NeedsScheduledReview(WorkspacePullRequest pullRequest)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);
        return NeedsReview(pullRequest) || (HasRules
            && ReviewSchedule.Missing(Load(pullRequest.Repository, pullRequest.PullRequest.Id), pullRequest.PullRequest, ActiveRules(), automatic: true).Rules.Count > 0);
    }

    /// <summary>Fetches the rules before the schedule asks what is missing. A conflict or a rule repository that does not answer
    /// keeps the rules the server has; the review itself reports it.</summary>
    public void RefreshRules()
    {
        try
        {
            SyncRules();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or TimeoutException)
        {
            // The schedule goes on with the rules that are there.
        }
    }

    private IReadOnlyList<Rule> ActiveRules() => HasRules ? Reviewer.Select(RuleLoader.Load(RulesFolder).Rules, null, null) : [];

    /// <summary>True when the pull request has no saved review of its current source commit: the webhook queues one.</summary>
    public bool NeedsReview(WorkspacePullRequest pullRequest)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);
        return !ReviewSchedule.IsCurrent(Load(pullRequest.Repository, pullRequest.PullRequest.Id), pullRequest.PullRequest);
    }

    /// <summary>Clones the rule repository when there is no clone yet; an existing clone stays as it is (local commits
    /// and cases are kept until they are pushed).</summary>
    public void EnsureRules()
    {
        if (!Directory.Exists(Path.Join(RulesFolder, ".git")))
        {
            SyncRules();
        }
    }

    /// <summary>One code repository of the project as the reports take it (change add-web-reporting): its saved reviews, the
    /// project's rule folder and rule repository.</summary>
    private Project ReportProject(int repository)
    {
        if (repository < 0 || repository >= _settings.CodeRepositories.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(repository), "no such code repository in the project");
        }

        return new Project(Name, _settings.CodeRepositories[repository], RulesFolder, null, _settings.RulesRepository, _settings.RulesBranch);
    }

    /// <summary>The pull requests of the period and which of them the rules of the scope do not cover yet; costs nothing.</summary>
    public QualityPlan PlanQuality(int repository, ReportPeriod period, bool includeOpen, QualityScope? scope)
    {
        EnsureRules();
        return new ReportingService(_environment).PlanQuality(ReportProject(repository), period, includeOpen, scope);
    }

    /// <summary>The quality report over the saved reviews of the plan; costs nothing.</summary>
    public QualityReport Quality(int repository, QualityPlan plan, DateOnly today) =>
        new ReportingService(_environment).Quality(ReportProject(repository), plan, today);

    /// <summary>The report against the period of the same length before, from saved reviews only.</summary>
    public QualityComparison CompareQuality(int repository, QualityReport now, bool includeOpen, DateOnly today) =>
        new ReportingService(_environment).Compare(ReportProject(repository), now, includeOpen, today);

    /// <summary>Reviews the pull requests of the plan that its scope does not cover yet; this costs money.</summary>
    public IReadOnlyList<ReviewRunLine> RunQuality(int repository, QualityPlan plan, string version, IProgress<ReviewStep>? steps = null,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        EnsureRules();
        WriteModels();
        return new ReportingService(_environment).RunQuality(ReportProject(repository), plan, new ReviewRunOptions().Parallel, version, steps, cancel);
    }

    /// <summary>Rule effectiveness from the shared statistics; <paramref name="threads"/> asks Azure DevOps for the comment threads.</summary>
    public EffectivenessReport Effectiveness(int repository, bool threads, CancellationToken cancel = default)
    {
        EnsureRules();
        return new ReportingService(_environment).Effectiveness(ReportProject(repository), null, threads, cancel);
    }

    /// <summary>Review coverage of the completed pull requests of the period.</summary>
    public CoverageReport Coverage(int repository, ReportPeriod period, string? group, DateOnly today)
    {
        EnsureRules();
        return new ReportingService(_environment).Coverage(ReportProject(repository), period, group, today);
    }

    /// <summary>The cost overview of the project's rule repository (change add-web-costs): execution and training per month and
    /// year, projections, rule development; <paramref name="refresh"/> reads the rule repository again.</summary>
    public CostOverview Costs(bool refresh, int? plannedRules, DateTimeOffset now)
    {
        EnsureRules();
        var project = new Project(Name, _settings.CodeRepositories.Count > 0 ? _settings.CodeRepositories[0] : _settings.RulesRepository, RulesFolder, null,
            _settings.RulesRepository, _settings.RulesBranch);
        return new CostService(_environment).Overview(project, refresh, plannedRules, now, Path.Join(_settings.Folder, "stats"));
    }

    /// <summary>The performance of the project's rules (change add-performance-reporting): reviews per period and per rule time,
    /// cost per run and findings, from the same records as <see cref="Costs"/>.</summary>
    public Yaar.Core.Stats.PerformanceReport Performance(bool refresh, DateTimeOffset now)
    {
        EnsureRules();
        var project = new Project(Name, _settings.CodeRepositories.Count > 0 ? _settings.CodeRepositories[0] : _settings.RulesRepository, RulesFolder, null,
            _settings.RulesRepository, _settings.RulesBranch);
        return new PerformanceService(_environment).Report(project, refresh, now, Path.Join(_settings.Folder, "stats"));
    }

    /// <summary>Who opened review threads in the completed pull requests of the last <paramref name="months"/> months of one
    /// code repository (change add-comment-analysis); kept in the project's discovery folder for the page, without counts.</summary>
    public ReviewerScan ScanReviewers(int repository, int months, DateTimeOffset now, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        EnsureRules();
        var scan = new DiscoveryService(_environment).Reviewers(ReportProject(repository), DiscoveryService.Start(now, months), now, progress, cancel);
        Directory.CreateDirectory(DiscoveryFolder);
        File.WriteAllText(Path.Join(DiscoveryFolder, ScanFile), System.Text.Json.JsonSerializer.Serialize(scan, ScanJson));
        return scan;
    }

    /// <summary>The last scan of <see cref="ScanReviewers"/>, or null.</summary>
    public ReviewerScan? LastScan()
    {
        var file = Path.Join(DiscoveryFolder, ScanFile);
        try
        {
            return File.Exists(file) ? System.Text.Json.JsonSerializer.Deserialize<ReviewerScan>(File.ReadAllText(file), ScanJson) : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>The people chosen in <c>yaar.json</c> of the local rule folder.</summary>
    public IReadOnlyList<DiscoveryReviewer> ChosenReviewers() => DiscoveryService.Chosen(RulesFolder);

    /// <summary>Saves the chosen people in <c>yaar.json</c> of the local rule folder; "Commit and push" sends it.</summary>
    public void SaveReviewers(IReadOnlyList<DiscoveryReviewer> reviewers)
    {
        EnsureRules();
        lock (RulesGate)
        {
            DiscoveryService.SaveChosen(RulesFolder, reviewers);
        }
    }

    /// <summary>Collects the review comments of the chosen people of one code repository into the project's discovery folder
    /// (no model call) and returns what reading them costs.</summary>
    public AnalysisEstimate CollectComments(int repository, int months, DateTimeOffset now, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        EnsureRules();
        var project = ReportProject(repository);
        new DiscoveryService(_environment).Collect(project, DiscoveryService.Start(now, months), now, null, sinceLast: false, progress, cancel);
        File.WriteAllText(Path.Join(DiscoveryFolder, RepositoryFile), repository.ToString(CultureInfo.InvariantCulture));
        return EstimateComments();
    }

    /// <summary>What reading the collected comments costs; 0 comments before the first collection.</summary>
    public AnalysisEstimate EstimateComments() => new CommentAnalysisService(_environment).Estimate(DiscoveryProject());

    /// <summary>Reads the collected comments with the project's model access and keeps the candidates; this costs money.</summary>
    public CommentAnalysis AnalyzeComments(DateTimeOffset now, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        EnsureRules();
        WriteModels();
        return new CommentAnalysisService(_environment).Analyze(DiscoveryProject(), now, progress, cancel);
    }

    /// <summary>The candidates of the last analysis, or null.</summary>
    public CommentAnalysis? Candidates() => new CommentAnalysisService(_environment).Load(DiscoveryProject());

    /// <summary>Writes draft rules with synthetic cases into the local rule folder; "Commit and push" sends them.</summary>
    public DraftsResult CreateDrafts(IReadOnlyList<string> keys, DateOnly today, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        EnsureRules();
        WriteModels();
        lock (RulesGate)
        {
            return new CommentAnalysisService(_environment).CreateDrafts(DiscoveryProject(), keys, today, progress, cancel);
        }
    }

    /// <summary>Adds synthetic cases to the rules that already check the chosen candidates, in the local rule folder.</summary>
    public CasesResult AddCommentCases(IReadOnlyList<string> keys, DateOnly today, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        EnsureRules();
        WriteModels();
        lock (RulesGate)
        {
            return new CommentAnalysisService(_environment).AddAsCases(DiscoveryProject(), keys, today, progress, cancel);
        }
    }

    /// <summary>Notes the chosen candidates in <c>evaluation/discovery.md</c> of the local rule folder.</summary>
    public IReadOnlyList<string> SkipCandidates(IReadOnlyList<string> keys, DateOnly today)
    {
        EnsureRules();
        lock (RulesGate)
        {
            return new CommentAnalysisService(_environment).Skip(DiscoveryProject(), keys, today);
        }
    }

    private string DiscoveryFolder => new DiscoveryService(_environment).Folder(new Project(Name, "", RulesFolder));

    private const string ScanFile = "reviewers.json";

    private const string RepositoryFile = "repository.txt";

    private static readonly System.Text.Json.JsonSerializerOptions ScanJson = new(System.Text.Json.JsonSerializerDefaults.Web);

    /// <summary>The project of the collected comments: the code repository they came from (the first one before any).</summary>
    private Project DiscoveryProject()
    {
        var file = Path.Join(DiscoveryFolder, RepositoryFile);
        var repository = File.Exists(file) && int.TryParse(File.ReadAllText(file).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            && index < _settings.CodeRepositories.Count ? index : 0;
        return _settings.CodeRepositories.Count == 0
            ? new Project(Name, _settings.RulesRepository, RulesFolder, null, _settings.RulesRepository, _settings.RulesBranch)
            : ReportProject(repository);
    }

    /// <summary>What one "Improve" of the rule costs: one model call (change add-rule-improve).</summary>
    public CostEstimate EstimateImprove(string ruleId)
    {
        RequireRuleId(ruleId);
        EnsureRules();
        return new RuleImproveService(_environment).Estimate(RulesFolder, ruleId);
    }

    /// <summary>Asks the model for a proposal to improve the rule; <paramref name="caseOnly"/> goes to step 3. This costs money.</summary>
    public ImproveProposal Improve(string ruleId, bool caseOnly, DateTimeOffset now, CancellationToken cancel = default)
    {
        RequireRuleId(ruleId);
        EnsureRules();
        WriteModels();
        return new RuleImproveService(_environment).Diagnose(RulesFolder, ruleId, caseOnly, now, cancel);
    }

    /// <summary>The open proposal of the rule, or null.</summary>
    public ImproveProposal? ImprovePending(string ruleId)
    {
        RequireRuleId(ruleId);
        return new RuleImproveService(_environment).Proposal(RulesFolder, ruleId);
    }

    /// <summary>The round the next proposal would be; above <see cref="RuleImproveService.MaxRounds"/> the admin decides.</summary>
    public int ImproveRound(string ruleId)
    {
        RequireRuleId(ruleId);
        return RuleImproveService.NextRound(RulesFolder, ruleId);
    }

    /// <summary>Writes the proposal into the local rule folder; "Commit and push" sends it. Measure again next.</summary>
    public ImproveAccepted AcceptImprove(string ruleId, DateOnly today)
    {
        RequireRuleId(ruleId);
        EnsureRules();
        lock (RulesGate)
        {
            return new RuleImproveService(_environment).Accept(RulesFolder, ruleId, today);
        }
    }

    /// <summary>Drops the open proposal.</summary>
    public void RejectImprove(string ruleId)
    {
        RequireRuleId(ruleId);
        new RuleImproveService(_environment).Reject(RulesFolder, ruleId);
    }

    /// <summary>Rules to measure: next step "measure" or measured with an older prompt (change add-web-train-parity).</summary>
    public IReadOnlyList<UntestedRule> Untested()
    {
        EnsureRules();
        return TrainService.Untested(RulesFolder);
    }

    /// <summary>Writes <c>## Examples</c> into every rule from its synthetic cases, in the local rule folder only; "Commit and
    /// push" sends it (change add-web-train-parity, design D2).</summary>
    public IReadOnlyList<RuleExamplesResult> WriteExamples()
    {
        EnsureRules();
        lock (RulesGate)
        {
            return RuleDocsService.WriteExamples(RulesFolder, null);
        }
    }

    /// <summary>Writes the wiki pages of the rules into the local rule folder; "Commit and push" sends them.</summary>
    public WikiResult WriteWiki()
    {
        EnsureRules();
        lock (RulesGate)
        {
            return RuleDocsService.WriteWiki(RulesFolder);
        }
    }

    /// <summary>A problem the rule did not find in a reviewed pull request becomes a bad case in the local rule folder, with
    /// <paramref name="comment"/>, what the rule missed.</summary>
    public AddedCase Missed(string repository, int pullRequest, string ruleId, string file, int? line, string? comment = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);
        RequireRuleId(ruleId);
        var path = (file ?? "").Trim().Replace('\\', '/');
        if (path.Length is 0 or > 400 || path.StartsWith('/') || path.Contains("..", StringComparison.Ordinal) || path.Any(char.IsControl))
        {
            throw new ArgumentException("give the file as a path in the repository, for example src/Orders/Worker.cs");
        }

        if (line is < 1)
        {
            throw new ArgumentException("the line is a number from 1");
        }

        EnsureRules();
        lock (RulesGate)
        {
            using var review = new ReviewService(_environment, repository);
            return review.Missed(RulesFolder, pullRequest, ruleId, path, line, comment);
        }
    }

    /// <summary>Observe rules with their readiness for released from the statistics, without asking Azure DevOps; empty when
    /// the project has no rules or no code repository yet.</summary>
    public IReadOnlyDictionary<string, EffectivenessRow> Readiness()
    {
        if (!HasRules || _settings.CodeRepositories.Count == 0)
        {
            return new Dictionary<string, EffectivenessRow>(StringComparer.Ordinal);
        }

        var project = ReportProject(0);
        using var workflow = new ReviewWorkflow(_environment, project);
        return ReportingService.Observed(workflow, project);
    }

    /// <summary>The address of the rule repository, as the cost sum compares projects.</summary>
    public string RulesRepository => _settings.RulesRepository;

    /// <summary>The rule runs of every saved review of the project: the basis of its estimates.</summary>
    private IEnumerable<RuleRun> EarlierRuns() => _settings.CodeRepositories
        .SelectMany(repository => ReviewStore.Latest(ReviewsFolder, repository))
        .SelectMany(saved => saved.Review.Runs ?? []);

    /// <summary>What a review of <paramref name="pullRequests"/> pull requests with the active rules may cost (change
    /// add-web-cost-estimate): rules × pull requests calls, priced with the mean of the project's earlier calls.</summary>
    public CostEstimate EstimateReview(int pullRequests)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pullRequests);
        return CostEstimate.FromMean(ActiveRules().Count * pullRequests, EarlierRuns());
    }

    /// <summary>What reviewing exactly these pull requests may cost: only the rules without a valid result run (change
    /// rerun-missing-rules).</summary>
    public CostEstimate EstimateReview(IReadOnlyList<WorkspacePullRequest> pullRequests)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        var rules = ActiveRules();
        return CostEstimate.FromMean(pullRequests.Sum(p => ReviewSchedule.Missing(Load(p.Repository, p.PullRequest.Id), p.PullRequest, rules).Rules.Count), EarlierRuns());
    }

    /// <summary>The saved reviews whose findings are not grouped yet and what grouping them costs (change add-finding-groups, D13).</summary>
    public (int Reviews, CostEstimate Cost) EstimateGrouping()
    {
        WriteModels();
        var parts = _settings.CodeRepositories.Select(repository =>
        {
            using var review = new ReviewService(_environment, repository);
            return review.Ungrouped(RulesFolder, null, ModelsFile);
        }).ToList();
        var priced = parts.Select(p => p.Cost.Usd).OfType<decimal>().ToList();
        return (parts.Sum(p => p.PullRequests.Count),
            new CostEstimate(parts.Sum(p => p.Cost.Calls), priced.Count == 0 ? null : priced.Sum(), 0, parts.Sum(p => p.Cost.Unpriced)));
    }

    /// <summary>Groups the findings of the saved reviews that are not grouped yet; no rule runs. Returns what happened, for the user.</summary>
    public string GroupSaved(string version, Action<string>? step = null, CancellationToken cancel = default)
    {
        WriteModels();
        return FindingGroupService.Summary([.. _settings.CodeRepositories.SelectMany(repository =>
        {
            using var review = new ReviewService(_environment, repository);
            return review.GroupSaved(RulesFolder, review.Ungrouped(RulesFolder, null, ModelsFile).PullRequests, new ReviewRunOptions(ModelsFile), version, step, cancel);
        })]);
    }

    /// <summary>What measuring <paramref name="ruleIds"/> in the gym may cost (change add-web-cost-estimate): cases × gym
    /// models × runs per rule, priced per model with the price list and the mean tokens of the project's earlier calls.</summary>
    public CostEstimate EstimateMeasure(IReadOnlyList<string> ruleIds)
    {
        ArgumentNullException.ThrowIfNull(ruleIds);
        EnsureRules();
        var loaded = RuleLoader.Load(RulesFolder);
        var expected = ExpectedFindings.Load(RulesFolder);
        var calls = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var id in ruleIds.Distinct(StringComparer.Ordinal))
        {
            var rule = loaded.Rules.FirstOrDefault(r => r.Id == id) ?? throw new ArgumentException($"rule '{id}' not found");
            var cases = expected.For(id).Count;
            foreach (var model in GymMeasure.SelectModels(rule, loaded.Config.Gym, null))
            {
                calls[model] = calls.GetValueOrDefault(model) + (cases * GymMeasure.DefaultRuns);
            }
        }

        IReadOnlyDictionary<string, Yaar.Core.Models.ModelPrice> prices = File.Exists(ModelsFile)
            ? Yaar.Core.Models.ModelSettings.Load(ModelsFile).Prices
            : new Dictionary<string, Yaar.Core.Models.ModelPrice>(StringComparer.Ordinal);
        return CostEstimate.ForModels(calls, EarlierRuns(), prices);
    }

    /// <summary>Cost and model calls of today's reviews of the project, for To do (change add-web-cost-estimate).</summary>
    public ReviewPulse Today(DateTimeOffset now)
    {
        IReadOnlySet<string> released = HasRules
            ? RuleLoader.Load(RulesFolder).Rules.Where(r => r.Enabled && r.Status == RuleStatus.Released).Select(r => r.Id).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        List<(ReviewResult Review, DateTimeOffset Saved)> saved = [.. _settings.CodeRepositories.SelectMany(repository => ReviewStore.Latest(ReviewsFolder, repository))];
        return ReportingService.Pulse(saved, released, now);
    }

    /// <summary>The ids of the rules with the address of their wiki page, null without a wiki; null when the rules were not fetched yet
    /// (change add-reference-links).</summary>
    public IReadOnlyDictionary<string, string?>? RulePages()
    {
        if (!HasRules)
        {
            return null;
        }

        var loaded = RuleLoader.Load(RulesFolder);
        return loaded.Rules.DistinctBy(r => r.Id, StringComparer.Ordinal).ToDictionary(r => r.Id, loaded.Config.Wiki.UrlOf, StringComparer.Ordinal);
    }

    /// <summary>The rules with their next step (change add-web-gym).</summary>
    public RulesOverview Rules()
    {
        EnsureRules();
        return ProjectService.Overview(RulesFolder, activeOnly: false);
    }

    /// <summary>Measures one rule in the gym with the gym models of <c>yaar.json</c> and saves the result in the rule
    /// folder.</summary>
    public MeasureResult Measure(string ruleId, IProgress<GymEvent>? progress = null, CancellationToken cancel = default)
    {
        RequireRuleId(ruleId);
        EnsureRules();
        WriteModels();
        var gym = new GymService(_environment);
        var prepared = gym.Prepare(new GymMeasureRequest(RulesFolder, ruleId, ModelsFile: ModelsFile, RunsFolder: Path.Join(_settings.Folder, "gym-runs")));
        using var measurement = prepared.Measurement
            ?? throw new InvalidOperationException(string.Join("; ", new[] { prepared.Error }.Concat(prepared.Problems).Where(p => !string.IsNullOrWhiteSpace(p))));
        var result = gym.Run(measurement, progress, cancel);
        GymService.SaveResult(measurement, result);
        return result;
    }

    /// <summary>The stored gym results of a rule.</summary>
    public GymShowResult GymResults(string ruleId)
    {
        RequireRuleId(ruleId);
        EnsureRules();
        if (File.Exists(ModelsFile) is false && _settings.ModelEndpoint is not null)
        {
            WriteModels();
        }

        return new GymService(_environment).Show(RulesFolder, ruleId, list: false, File.Exists(ModelsFile) ? ModelsFile : null);
    }

    /// <summary>Releases a rule as observe or released with a commit in the local rule folder; <see cref="Push"/> sends it.</summary>
    public ReleaseOutcome Release(string ruleId, RuleStatus status)
    {
        RequireRuleId(ruleId);
        EnsureRules();
        lock (RulesGate)
        {
            return new GymService(_environment).Release(RulesFolder, ruleId, status, null, null, null, commit: true);
        }
    }

    /// <summary>The rule folder against its branch as of <see cref="RulesFetched"/>: ahead (commits to push), behind, local changes. Asks
    /// no server, so a page can show it (change change-web-jobs).</summary>
    public RuleFolderState? RulesState() =>
        HasRules ? new RuleRepository(_environment.Git).State(RulesFolder, _settings.RulesBranch, fetch: false) : null;

    /// <summary>The rule repository was cloned.</summary>
    public bool HasRules => Directory.Exists(Path.Join(RulesFolder, ".git"));

    /// <summary>When the server was last asked for new rules, or null.</summary>
    public DateTimeOffset? RulesFetched => File.Exists(FetchMark) ? File.GetLastWriteTimeUtc(FetchMark) : null;

    private string FetchMark => Path.Join(_settings.Folder, "rules-fetched");

    /// <summary>Asks the server for new rules without changing the rule folder; the first time it clones. For a job: it can take
    /// long.</summary>
    public void FetchRules()
    {
        lock (RulesGate)
        {
            if (!HasRules)
            {
                SyncRules();
            }
            else if (new RuleRepository(_environment.Git).State(RulesFolder, _settings.RulesBranch, fetch: true)?.FetchProblem is { } problem)
            {
                throw new InvalidOperationException(problem);
            }

            File.WriteAllText(FetchMark, "");
        }
    }

    /// <summary>Files changed in the rule folder and not committed yet (pull request cases of "Wrong").</summary>
    public IReadOnlyList<string> RulesChanges()
    {
        if (!Directory.Exists(Path.Join(RulesFolder, ".git")))
        {
            return [];
        }

        var status = _environment.Git.Run(RulesFolder, "status", "--porcelain");
        return status.Succeeded ? [.. status.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)] : [];
    }

    /// <summary>Brings the releases and test cases of this server to the rule branch (change fix-web-rule-publish): commits what
    /// is not committed, puts it on the newest state of the branch, then publishes it the way the manager does, through a pull
    /// request that completes by itself (<see cref="PublishService"/>). A rule repository outside Azure DevOps has no such pull
    /// request; there the branch is pushed.</summary>
    public RulesPublished Push(string by)
    {
        EnsureRules();
        lock (RulesGate)
        {
            if (RulesChanges().Count > 0)
            {
                _environment.Git.Check(RulesFolder, "add", "--all");
                _environment.Git.Check(RulesFolder, "commit", "--quiet", "-m", $"YAAR Web: cases and changes from {by}");
            }

            SyncRules();
            var rules = new RuleRepository(_environment.Git);
            var (changed, deleted) = rules.OwnFiles(RulesFolder, _settings.RulesBranch);
            if (changed.Count + deleted.Count == 0)
            {
                return new RulesPublished("Nothing to push: everything is on " + _settings.RulesBranch + ".", true);
            }

            if (!IsAzureDevOps(_settings.RulesRepository))
            {
                return new RulesPublished("Pushed: " + rules.Push(RulesFolder, _settings.RulesBranch), true);
            }

            var publish = new PublishService(_environment) { Wait = PublishWait };
            if (publish.Open() is [var open, ..])
            {
                return new RulesPublished(string.Create(CultureInfo.InvariantCulture,
                    $"Pull request {open.Id} of this server is still open{Waits(open.Blocking)}. What changed since goes with the next click after it is completed."), false);
            }

            var outcome = publish.Publish(new Project(Name, _settings.RulesRepository, RulesFolder, null, _settings.RulesRepository, _settings.RulesBranch),
                changed, deleted, "YAAR Web: rules and test cases from " + by, "Releases, gym results and test cases of YAAR Web. Opened by YAAR; completes by itself.");
            if (outcome.Problem is { } problem)
            {
                throw new InvalidOperationException(problem);
            }

            if (outcome.PullRequest is not null)
            {
                rules.MarkPublished(RulesFolder);
            }

            if (outcome.Completed)
            {
                SyncRules();
            }

            return new RulesPublished(outcome.Completed ? "Pushed: " + outcome.Describe("Changes", "Changes") : outcome.Describe("Changes", "Changes"), outcome.Completed);
        }
    }

    /// <summary>How long "Commit and push" waits for its pull request; tests set it to zero.</summary>
    public TimeSpan PublishWait { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>The way out of a conflict: the rule folder gets the state of the branch, the work of this server stays in a local
    /// branch of the folder. Returns its name.</summary>
    public string TakeRulesBranch()
    {
        EnsureRules();
        lock (RulesGate)
        {
            return new RuleRepository(_environment.Git).TakeBranch(RulesFolder, _settings.RulesBranch, DateTimeOffset.UtcNow);
        }
    }

    private static string Waits(IReadOnlyList<string>? blocking) => blocking is { Count: > 0 } ? " and waits for: " + string.Join(", ", blocking) : "";

    private static bool IsAzureDevOps(string url)
    {
        try
        {
            AzureDevOpsRepo.Parse(url);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Collects the usage of the saved reviews into the branch <c>yaar-stats</c> of the rule repository
    /// (decision 37), as <c>yaar stats collect</c>; the scheduled run calls it once a day.</summary>
    public StatsCollectResult CollectStats()
    {
        EnsureRules();
        return new StatsService(_environment).Collect(RulesFolder, Path.Join(_settings.Folder, "stats"));
    }

    /// <summary>A rule id is letters, digits, dots, hyphens and underscores; anything else never reaches a path.</summary>
    private static void RequireRuleId(string ruleId)
    {
        if (string.IsNullOrEmpty(ruleId) || ruleId.Length > 100 || !ruleId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') || ruleId.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException($"not a rule id: {ruleId}", nameof(ruleId));
        }
    }

    private string Redact(string message)
    {
        foreach (var secret in new[] { _settings.Token, _settings.ApiKey }.Where(s => s.Length > 0))
        {
            message = message.Replace(secret, "***", StringComparison.Ordinal);
        }

        return message;
    }
}
