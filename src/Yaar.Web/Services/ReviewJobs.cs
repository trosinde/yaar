using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Yaar.Application;
using Yaar.Core.Review;
using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>Builds the workspace of a project with its decrypted secrets; folder <c>/data/projects/&lt;name&gt;</c>.</summary>
public sealed class WorkspaceFactory(WebPaths paths, SecretBox secrets)
{
    private readonly WebPaths _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly SecretBox _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));

    /// <summary>For tests: model and Azure DevOps calls go to this handler instead of the network.</summary>
    public HttpMessageHandler? Handler { get; init; }

    /// <summary>The workspace of <paramref name="project"/>; git in it stops with <paramref name="cancel"/>.</summary>
    public ProjectWorkspace Open(WebProject project, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        var endpoint = Uri.TryCreate(project.ModelEndpoint, UriKind.Absolute, out var uri) ? uri : null;
        return new ProjectWorkspace(
            new WorkspaceSettings(project.Name, _paths.ProjectFolder(project.Name), ProjectStore.Lines(project.CodeRepositories),
                project.RulesRepository, project.RulesBranch, endpoint, _secrets.Unprotect(project.ProtectedToken), _secrets.Unprotect(project.ProtectedApiKey)),
            Handler, cancel);
    }
}

/// <summary>How a review was started: by hand (only admins of the project), by the schedule or by a webhook.</summary>
public enum ReviewTrigger
{
    Hand,
    Schedule,
    Webhook,
}

/// <summary>A review that waits, runs or ran; kept in memory for the jobs list, written to the audit log when it ends.</summary>
public sealed class WebJob
{
    public required int Id { get; init; }
    public required int ProjectId { get; init; }
    public required string Project { get; init; }
    /// <summary>review, gym or rules (fetching the rules).</summary>
    public string Kind { get; init; } = "review";
    public string? RuleId { get; init; }
    public required string Repository { get; init; }
    public required int PullRequest { get; init; }
    public required string Title { get; init; }
    public required ReviewTrigger Trigger { get; init; }
    public required string StartedBy { get; init; }
    /// <summary>The row that keeps the job over a restart.</summary>
    public int StoredId { get; set; }
    public DateTimeOffset Queued { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? Started { get; set; }
    public DateTimeOffset? Finished { get; set; }

    /// <summary>waiting, running, done, failed, stopped.</summary>
    public string State { get; set; } = "waiting";
    public string Step { get; set; } = "";
    public int Findings { get; set; }
    public string? Error { get; set; }

    /// <summary>Who stopped the job; null when nobody did.</summary>
    public string? StoppedBy { get; set; }

    public bool Active => State is "waiting" or "running";
}

/// <summary>The queue of the container (concept: long runs do not depend on the browser; change change-web-jobs). One job at a time per
/// project and at most <see cref="MaxProjects"/> projects at once, so a project that hangs stops no other. What waits is in the
/// database and goes on after a restart; what already waits or runs is not queued twice.</summary>
public sealed partial class ReviewJobs(IServiceScopeFactory scopes, WorkspaceFactory workspaces, ILogger<ReviewJobs> logger) : BackgroundService
{
    /// <summary>Projects that work at the same time; more would only share the same model endpoint and disk.</summary>
    public const int MaxProjects = 3;

    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly ConcurrentDictionary<int, WebJob> _jobs = new();
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly WorkspaceFactory _workspaces = workspaces ?? throw new ArgumentNullException(nameof(workspaces));
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _stops = new();
    private int _next;

    /// <summary>The newest jobs first, at most 50.</summary>
    public IReadOnlyList<WebJob> All => [.. _jobs.Values.OrderByDescending(j => j.Id).Take(50)];

    public int Running => _jobs.Values.Count(j => j.Active);

    /// <summary>A job of the project waits or runs (change add-review-transfer: no import meanwhile).</summary>
    public bool Busy(int projectId) => _jobs.Values.Any(j => j.Active && j.ProjectId == projectId);

    /// <summary>The server decides, not the page: without endpoint and key nothing that needs a model is queued
    /// (decision 87).</summary>
    private static void RequireModelAccess(WebProject project)
    {
        if (!project.HasModelAccess)
        {
            throw new InvalidOperationException(ModelAccessRule.Hint);
        }
    }

    /// <summary>Queues a review unless the same pull request already waits or runs; returns the job.</summary>
    public WebJob Enqueue(WebProject project, string repository, int pullRequest, string title, ReviewTrigger trigger, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        RequireModelAccess(project);
        return Add(j => j.Repository == repository && j.PullRequest == pullRequest, project, "review", null, repository, pullRequest, title, trigger, by);
    }

    /// <summary>Queues a gym measurement of one rule unless it already waits or runs.</summary>
    public WebJob EnqueueGym(WebProject project, string ruleId, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        RequireModelAccess(project);
        return Add(j => j.RuleId == ruleId, project, "gym", ruleId, "", 0, "Measure " + ruleId, ReviewTrigger.Hand, by);
    }

    /// <summary>Queues the reviews the quality report of a code repository still needs (change add-web-reporting): one job that
    /// plans again when it runs and reviews what the rules of the scope do not cover. The period and options travel in
    /// <see cref="WebJob.RuleId"/>, so the job survives a restart.</summary>
    public WebJob EnqueueQuality(WebProject project, string repository, QualityJob options, int pullRequests, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(options);
        RequireModelAccess(project);
        var title = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Quality report: review {pullRequests} pull request(s)");
        return Add(j => j.Repository == repository, project, "quality", options.ToString(), repository, 0, title, ReviewTrigger.Hand, by);
    }

    /// <summary>Queues the grouping of findings with one cause in the saved reviews that are not grouped yet (change add-finding-groups).
    /// No rule runs.</summary>
    public WebJob EnqueueGrouping(WebProject project, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        RequireModelAccess(project);
        return Add(_ => true, project, "group", null, "", 0, "Group findings", ReviewTrigger.Hand, by);
    }

    /// <summary>Queues a look at the rule repository: the first clone, or what is new on the branch. Asks no model.</summary>
    public WebJob EnqueueRules(WebProject project, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        return Add(_ => true, project, "rules", null, "", 0, "Fetch the rules", ReviewTrigger.Hand, by);
    }

    /// <summary>Queues a step of rule discovery from review comments (change add-comment-analysis): <c>scan:&lt;repository&gt;:&lt;months&gt;</c>
    /// and <c>collect:&lt;repository&gt;:&lt;months&gt;</c> ask no model; <c>analyze</c>, <c>drafts:&lt;keys&gt;</c> and
    /// <c>cases:&lt;keys&gt;</c> do. One discovery step per project at a time.</summary>
    public WebJob EnqueueDiscovery(WebProject project, string step, string title, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(step);
        if (!step.StartsWith("scan:", StringComparison.Ordinal) && !step.StartsWith("collect:", StringComparison.Ordinal))
        {
            RequireModelAccess(project);
        }

        return Add(_ => true, project, "discovery", step, "", 0, title, ReviewTrigger.Hand, by);
    }

    /// <summary>True while "Improve" of this rule waits or runs.</summary>
    public bool IsImproving(int projectId, string ruleId) =>
        _jobs.Values.Any(j => j.Active && j.ProjectId == projectId && j.Kind == "discovery"
            && (j.RuleId ?? "").StartsWith("improve:" + ruleId + ":", StringComparison.Ordinal));

    /// <summary>The newest discovery step of a project, or null.</summary>
    public WebJob? LastDiscovery(int projectId) => _jobs.Values.Where(j => j.ProjectId == projectId && j.Kind == "discovery").MaxBy(j => j.Id);

    /// <summary>The newest look at the rule repository of a project, or null.</summary>
    public WebJob? LastRules(int projectId) => _jobs.Values.Where(j => j.ProjectId == projectId && j.Kind == "rules").MaxBy(j => j.Id);

    private WebJob Add(Func<WebJob, bool> same, WebProject project, string kind, string? ruleId, string repository, int pullRequest, string title,
        ReviewTrigger trigger, string by)
    {
        lock (_jobs)
        {
            if (_jobs.Values.FirstOrDefault(j => j.Active && j.ProjectId == project.Id && j.Kind == kind && same(j)) is { } existing)
            {
                return existing;
            }

            var job = new WebJob
            {
                Id = Interlocked.Increment(ref _next),
                ProjectId = project.Id,
                Project = project.Name,
                Kind = kind,
                RuleId = ruleId,
                Repository = repository,
                PullRequest = pullRequest,
                Title = title,
                Trigger = trigger,
                StartedBy = by,
            };
            Store(job);
            _jobs[job.Id] = job;
            foreach (var old in _jobs.Values.Where(j => !j.Active).OrderByDescending(j => j.Id).Skip(100).ToList())
            {
                _jobs.TryRemove(old.Id, out _);
            }

            _wake.Writer.TryWrite(true);
            return job;
        }
    }

    private void Store(WebJob job)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        var row = new StoredJob
        {
            ProjectId = job.ProjectId,
            Kind = job.Kind,
            RuleId = job.RuleId,
            Repository = job.Repository,
            PullRequest = job.PullRequest,
            Title = job.Title,
            Trigger = job.Trigger.ToString(),
            StartedBy = job.StartedBy,
            Queued = job.Queued,
        };
        db.StoredJobs.Add(row);
        db.SaveChanges();
        job.StoredId = row.Id;
    }

    /// <summary>Marks the stored job as running or waiting, or removes it with null.</summary>
    private void Mark(WebJob job, bool? running)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        if (db.StoredJobs.FirstOrDefault(j => j.Id == job.StoredId) is not { } row)
        {
            return; // the project was deleted
        }

        if (running is { } now)
        {
            row.Running = now;
        }
        else
        {
            db.StoredJobs.Remove(row);
        }

        db.SaveChanges();
    }

    /// <summary>Reads the jobs a restart left behind: what waited waits again; what the server was killed in is shown as failed and not
    /// started again by itself, because it may be what killed it.</summary>
    public void Restore()
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        var names = db.Projects.AsNoTracking().ToDictionary(p => p.Id, p => p.Name);
        lock (_jobs)
        {
            var known = _jobs.Values.Select(j => j.StoredId).ToHashSet();
            foreach (var row in db.StoredJobs.OrderBy(j => j.Id).ToList().Where(r => !known.Contains(r.Id)))
            {
                var job = new WebJob
                {
                    Id = Interlocked.Increment(ref _next),
                    StoredId = row.Id,
                    ProjectId = row.ProjectId,
                    Project = names.GetValueOrDefault(row.ProjectId, ""),
                    Kind = row.Kind,
                    RuleId = row.RuleId,
                    Repository = row.Repository,
                    PullRequest = row.PullRequest,
                    Title = row.Title,
                    Trigger = Enum.TryParse<ReviewTrigger>(row.Trigger, out var trigger) ? trigger : ReviewTrigger.Hand,
                    StartedBy = row.StartedBy,
                    Queued = row.Queued,
                };
                if (row.Running)
                {
                    job.State = "failed";
                    job.Step = "failed";
                    job.Error = "The server stopped in the middle of this job. Start it again.";
                    job.Finished = DateTimeOffset.UtcNow;
                    db.StoredJobs.Remove(row);
                }

                _jobs[job.Id] = job;
            }
        }

        db.SaveChanges();
        _wake.Writer.TryWrite(true);
    }

    /// <summary>Stops a job that waits or runs; false when it has ended already. The page checks the right.</summary>
    public bool Stop(int id, string by)
    {
        lock (_jobs)
        {
            if (!_jobs.TryGetValue(id, out var job) || !job.Active || job.StoppedBy is not null)
            {
                return false;
            }

            job.StoppedBy = by;
            if (_stops.TryGetValue(id, out var stop))
            {
                job.Step = "stopping";
                stop.Cancel();
            }
            else
            {
                // Still in the queue: it ends here, so the same pull request can be started again at once.
                job.State = "stopped";
                job.Step = "stopped by " + by;
                job.Finished = DateTimeOffset.UtcNow;
                Mark(job, null);
            }

            return true;
        }
    }

    /// <summary>Stops every job of a project, before the project is deleted.</summary>
    public void StopAll(int projectId, string by)
    {
        foreach (var job in _jobs.Values.Where(j => j.Active && j.ProjectId == projectId).ToList())
        {
            Stop(job.Id, by);
        }
    }

    /// <summary>True while a measurement of this rule waits or runs.</summary>
    public bool IsMeasuring(int projectId, string ruleId) =>
        _jobs.Values.Any(j => j.Active && j.ProjectId == projectId && j.Kind == "gym" && j.RuleId == ruleId);

    /// <summary>True while a review of this pull request waits or runs.</summary>
    public bool IsActive(int projectId, string repository, int pullRequest) =>
        _jobs.Values.Any(j => j.Active && j.ProjectId == projectId && j.Repository == repository && j.PullRequest == pullRequest);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Restore();
        var running = new List<Task>();
        try
        {
            while (await _wake.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
            {
                _wake.Reader.TryRead(out _);
                running.RemoveAll(t => t.IsCompleted);
                while (Next() is { } job)
                {
                    running.Add(Task.Run(() => RunAsync(job, stoppingToken), CancellationToken.None));
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The server stops.
        }

        await Task.WhenAll(running).ConfigureAwait(false);
    }

    /// <summary>Takes the oldest waiting job of a project that does nothing at the moment, or null.</summary>
    internal WebJob? Next()
    {
        lock (_jobs)
        {
            var busy = _jobs.Values.Where(j => j.State == "running").Select(j => j.ProjectId).ToHashSet();
            var job = busy.Count >= MaxProjects ? null : _jobs.Values.Where(j => j.State == "waiting" && !busy.Contains(j.ProjectId)).MinBy(j => j.Id);
            if (job is not null)
            {
                _stops[job.Id] = new CancellationTokenSource();
                job.State = "running";
                job.Started = DateTimeOffset.UtcNow;
                job.Step = job.Kind switch
                {
                    "rules" => "fetching the rules",
                    "discovery" or "group" => "starting",
                    _ => "fetching the pull request",
                };
            }

            return job;
        }
    }

    private async Task RunAsync(WebJob job, CancellationToken stoppingToken)
    {
        using var mine = _stops[job.Id];
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, mine.Token);
        var cancel = stop.Token;
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        try
        {
            Mark(job, true);
            var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == job.ProjectId, cancel).ConfigureAwait(false)
                ?? throw new InvalidOperationException("the project was deleted");
            var workspace = _workspaces.Open(project, cancel);
            if (job.Kind == "rules")
            {
                await Task.Run(workspace.FetchRules, cancel).ConfigureAwait(false);
                job.State = "done";
                job.Step = "done";
                return;
            }

            if (job.Kind == "gym")
            {
                job.Step = "preparing the cases";
                var gymProgress = new Progress<GymEvent>(e => job.Step = e is GymRunFinished run
                    ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"run {run.Done} of {run.Total}")
                    : job.Step);
                var measured = await Task.Run(() => workspace.Measure(job.RuleId!, gymProgress, cancel), cancel).ConfigureAwait(false);
                job.State = "done";
                job.Step = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"done · {measured.Models.Count} model(s)");
                return;
            }

            if (job.Kind == "group")
            {
                job.Step = await Task.Run(() => workspace.GroupSaved(Version, step => job.Step = step, cancel), cancel).ConfigureAwait(false);
                job.State = "done";
                return;
            }

            if (job.Kind == "discovery")
            {
                job.Step = await Task.Run(() => Discover(job, project, workspace, cancel), cancel).ConfigureAwait(false);
                job.State = "done";
                return;
            }

            if (job.Kind == "quality")
            {
                var options = QualityJob.Parse(job.RuleId ?? "");
                var index = workspace.CodeRepositories.ToList().IndexOf(job.Repository);
                var steps = new Progress<ReviewStep>(s => job.Step = string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"pull request {s.Index + 1} of {s.Count} · {s.Text}"));
                var lines = await Task.Run(() =>
                {
                    var plan = workspace.PlanQuality(index, options.Period, options.IncludeOpen, options.Scope);
                    return workspace.RunQuality(index, plan, Version, steps, cancel);
                }, cancel).ConfigureAwait(false);
                job.State = "done";
                job.Step = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"done · {lines.Count} pull request(s)");
                return;
            }

            var progress = new Progress<ReviewProgress>(p => job.Step = p.Phase == ReviewPhase.Fetching
                ? "fetching the pull request"
                : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"rule {p.Done} of {p.Total}{(p.RuleId is null ? "" : " · " + p.RuleId)}"));
            var review = await Task.Run(() => workspace.Review(job.Repository, job.PullRequest, Version, progress,
                automatic: job.Trigger != ReviewTrigger.Hand, cancel), cancel).ConfigureAwait(false);
            job.Findings = review.Result.Findings.Count;
            job.State = "done";
            job.Step = (review.Result.Errors.Count == 0 ? "done" : $"done with {review.Result.Errors.Count} error(s)") + review.Note;
        }
        catch (Exception) when (job.StoppedBy is not null)
        {
            job.State = "stopped";
            job.Step = "stopped by " + job.StoppedBy;
        }
        catch (Exception) when (stoppingToken.IsCancellationRequested)
        {
            // The server stops: the job waits in the database and runs after the next start.
            job.State = "waiting";
            job.Step = "waits for the next start";
        }
        catch (Exception ex)
        {
            job.State = "failed";
            job.Error = ex.Message;
            job.Step = "failed";
            LogFailed(logger, job.Title, job.Project, ex.Message);
        }
        finally
        {
            lock (_jobs)
            {
                _stops.TryRemove(job.Id, out _);
            }

            await EndAsync(job, db).ConfigureAwait(false);
            _wake.Writer.TryWrite(true);
        }
    }

    /// <summary>Runs one step of rule discovery and returns the text of the finished job. New drafts are measured in the gym
    /// right after ("Create drafts and measure").</summary>
    private string Discover(WebJob job, WebProject project, ProjectWorkspace workspace, CancellationToken cancel)
    {
        var parts = (job.RuleId ?? "").Split(':', 3);
        var steps = new Progress<string>(text => job.Step = text);
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        int Number(int index) => parts.Length > index && int.TryParse(parts[index], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
            ? n
            : throw new InvalidOperationException("the discovery step is incomplete: " + job.RuleId);
        string[] Keys() => parts.Length > 1 ? parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];
        switch (parts[0])
        {
            case "scan":
                var scan = workspace.ScanReviewers(Number(1), Number(2), now, steps, cancel);
                return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"done · {scan.Reviewers.Count} people in {scan.PullRequests} pull requests");
            case "collect":
                var estimate = workspace.CollectComments(Number(1), Number(2), now, steps, cancel);
                return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"done · {estimate.Comments} comments");
            case "analyze":
                var analysis = workspace.AnalyzeComments(now, steps, cancel);
                return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"done · {analysis.Candidates.Count} candidates");
            case "drafts":
                var drafts = workspace.CreateDrafts(Keys(), today, steps, cancel);
                foreach (var draft in drafts.Drafts)
                {
                    EnqueueGym(project, draft.RuleId, job.StartedBy);
                }

                return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"done · {drafts.Drafts.Count} draft(s), measured next")
                    + (drafts.Problems.Count == 0 ? "" : " · not written: " + string.Join("; ", drafts.Problems));
            case "improve":
                // improve:<rule>:<case> – one proposal for the rule; "case" goes to step 3 (change add-rule-improve).
                var proposal = workspace.Improve(parts.Length > 1 ? parts[1] : "", parts.Length > 2 && parts[2] == "case", now, cancel);
                return "done · " + proposal.Step;
            case "cases":
                var cases = workspace.AddCommentCases(Keys(), today, steps, cancel);
                return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"done · {cases.Cases.Count} case(s)")
                    + (cases.Problems.Count == 0 ? "" : " · not added: " + string.Join("; ", cases.Problems));
            default:
                throw new InvalidOperationException("unknown discovery step: " + job.RuleId);
        }
    }

    private async Task EndAsync(WebJob job, WebDb db)
    {
        if (job.State == "waiting")
        {
            Mark(job, false);
            return;
        }

        job.Finished = DateTimeOffset.UtcNow;
        Mark(job, null);
        if (job.Kind == "rules")
        {
            return; // reading changes nothing
        }

        db.AuditEntries.Add(new AuditEntry
        {
            At = DateTimeOffset.UtcNow,
            Who = job.StoppedBy ?? job.StartedBy,
            What = job.Kind == "gym"
                ? $"measured {job.RuleId} in {job.Project}: {job.State}"
                : job.Kind == "quality"
                ? $"reviews for the quality report in {job.Project}: {job.State}"
                : job.Kind == "group"
                ? $"grouping of findings in {job.Project}: {job.State}"
                : job.Kind == "discovery"
                ? $"rule discovery ({job.RuleId?.Split(':')[0]}) in {job.Project}: {job.State}"
                : $"review of pull request {job.PullRequest} in {job.Project} ({job.Trigger.ToString().ToLowerInvariant()}): {job.State}",
        });
        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private static string Version => typeof(ReviewJobs).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    [LoggerMessage(Level = Microsoft.Extensions.Logging.LogLevel.Warning, Message = "Job {Title} in {Project} failed: {Error}")]
    private static partial void LogFailed(ILogger logger, string title, string project, string error);
}

/// <summary>The scheduled review (change add-web-review): every minute it looks at the projects with automatic reviews
/// and, when their interval has passed, queues every open pull request whose current commit has no review yet.</summary>
public sealed class ReviewScheduler(IServiceScopeFactory scopes, WorkspaceFactory workspaces, ReviewJobs jobs, WebPaths paths, TimeProvider time) : BackgroundService
{
    private readonly ConcurrentDictionary<int, DateTimeOffset> _lastLook = new();
    private readonly ConcurrentDictionary<int, DateTimeOffset> _lastStats = new();
    private DateTimeOffset? _lastCleanUp;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        do
        {
            try
            {
                await LookAsync(stoppingToken).ConfigureAwait(false);
                await CollectStatsAsync(stoppingToken).ConfigureAwait(false);
                await CleanUpAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException or IOException)
            {
                // The next minute tries again; the jobs list shows the reviews that failed.
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    /// <summary>Once a day per project with a rule folder: the usage of its reviews into the branch <c>yaar-stats</c>.</summary>
    public async Task CollectStatsAsync(CancellationToken cancel)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        var now = time.GetUtcNow();
        foreach (var project in await db.Projects.AsNoTracking().ToListAsync(cancel).ConfigureAwait(false))
        {
            if (_lastStats.TryGetValue(project.Id, out var last) && !ReviewSchedule.IsDue(last, now, TimeSpan.FromDays(1)))
            {
                continue;
            }

            _lastStats[project.Id] = now;
            var workspace = workspaces.Open(project, cancel);
            if (Directory.Exists(Path.Join(workspace.RulesFolder, ".git")) && Directory.Exists(Path.Join(workspace.ReviewsFolder)))
            {
                await Task.Run(() => workspace.CollectStats(), cancel).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Once a day: the repository caches of all projects back below their limits, and the rest of deleted projects removed
    /// (change fix-cache-limits).</summary>
    public async Task CleanUpAsync(CancellationToken cancel)
    {
        var now = time.GetUtcNow();
        if (!ReviewSchedule.IsDue(_lastCleanUp, now, TimeSpan.FromDays(1)))
        {
            return;
        }

        _lastCleanUp = now;
        ProjectWorkspace.RemoveDeleted(paths.Projects);
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        var projects = await db.Projects.AsNoTracking().ToListAsync(cancel).ConfigureAwait(false);
        foreach (var workspace in projects.Where(p => Directory.Exists(paths.ProjectFolder(p.Name))).Select(p => workspaces.Open(p, cancel)))
        {
            try
            {
                await Task.Run(() => workspace.PruneCache(), cancel).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                // One busy cache must not keep the others from being cleaned; the next day tries it again.
            }
        }
    }

    /// <summary>One look at every project with automatic reviews whose interval has passed; returns the queued jobs.</summary>
    public async Task<IReadOnlyList<WebJob>> LookAsync(CancellationToken cancel)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        var queued = new List<WebJob>();
        var now = time.GetUtcNow();
        foreach (var project in await db.Projects.AsNoTracking().Where(p => p.AutoReview).ToListAsync(cancel).ConfigureAwait(false))
        {
            if (_lastLook.TryGetValue(project.Id, out var last) && !ReviewSchedule.IsDue(last, now, TimeSpan.FromMinutes(project.PollMinutes)))
            {
                continue;
            }

            _lastLook[project.Id] = now;
            if (!project.HasModelAccess)
            {
                continue; // the schedule stays on and works again once a key is stored
            }

            var workspace = workspaces.Open(project, cancel);
            // New and changed rules count too (change rerun-missing-rules), so the rules are fetched before the question.
            await Task.Run(workspace.RefreshRules, cancel).ConfigureAwait(false);
            var open = await Task.Run(() => workspace.OpenPullRequests(), cancel).ConfigureAwait(false);
            foreach (var pullRequest in open.PullRequests.Where(p => !jobs.IsActive(project.Id, p.Repository, p.PullRequest.Id) && workspace.NeedsScheduledReview(p)))
            {
                queued.Add(jobs.Enqueue(project, pullRequest.Repository, pullRequest.PullRequest.Id, pullRequest.PullRequest.Title, ReviewTrigger.Schedule, "schedule"));
            }
        }

        return queued;
    }
}

/// <summary>Period and options of a quality-report job (change add-web-reporting), kept as text in the job's rule field.</summary>
public sealed record QualityJob(ReportPeriod Period, bool IncludeOpen, QualityScope? Scope)
{
    public override string ToString() => string.Join('|',
        Period.From.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        Period.To.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        IncludeOpen ? "open" : "completed",
        Scope switch { QualityScope.Released => "released", QualityScope.ReleasedAndObserve => "observe", _ => "default" });

    /// <summary>The options of <see cref="ToString"/>; throws on anything else.</summary>
    public static QualityJob Parse(string text)
    {
        var parts = (text ?? "").Split('|');
        if (parts.Length != 4
            || !DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var from)
            || !DateOnly.TryParseExact(parts[1], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var to))
        {
            throw new InvalidOperationException("the options of the quality report job are not readable");
        }

        QualityScope? scope = parts[3] switch { "released" => QualityScope.Released, "observe" => QualityScope.ReleasedAndObserve, _ => null };
        return new QualityJob(new ReportPeriod(from, to), parts[2] == "open", scope);
    }
}
