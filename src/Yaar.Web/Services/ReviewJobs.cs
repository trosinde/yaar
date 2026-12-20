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
    /// <summary>review or gym.</summary>
    public string Kind { get; init; } = "review";
    public string? RuleId { get; init; }
    public required string Repository { get; init; }
    public required int PullRequest { get; init; }
    public required string Title { get; init; }
    public required ReviewTrigger Trigger { get; init; }
    public required string StartedBy { get; init; }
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

/// <summary>The review queue of the container (concept: long runs do not depend on the browser). One review at a time;
/// a pull request already waiting or running is not queued twice.</summary>
public sealed partial class ReviewJobs(IServiceScopeFactory scopes, WorkspaceFactory workspaces, ILogger<ReviewJobs> logger) : BackgroundService
{
    private readonly Channel<WebJob> _queue = Channel.CreateUnbounded<WebJob>();
    private readonly ConcurrentDictionary<int, WebJob> _jobs = new();
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly WorkspaceFactory _workspaces = workspaces ?? throw new ArgumentNullException(nameof(workspaces));
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _stops = new();
    private int _next;

    /// <summary>The newest jobs first, at most 50.</summary>
    public IReadOnlyList<WebJob> All => [.. _jobs.Values.OrderByDescending(j => j.Id).Take(50)];

    public int Running => _jobs.Values.Count(j => j.Active);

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
        lock (_jobs)
        {
            var existing = _jobs.Values.FirstOrDefault(j => j.Active && j.ProjectId == project.Id && j.Repository == repository && j.PullRequest == pullRequest);
            if (existing is not null)
            {
                return existing;
            }

            var job = new WebJob
            {
                Id = Interlocked.Increment(ref _next),
                ProjectId = project.Id,
                Project = project.Name,
                Repository = repository,
                PullRequest = pullRequest,
                Title = title,
                Trigger = trigger,
                StartedBy = by,
            };
            _jobs[job.Id] = job;
            foreach (var old in _jobs.Values.Where(j => !j.Active).OrderByDescending(j => j.Id).Skip(100).ToList())
            {
                _jobs.TryRemove(old.Id, out _);
            }

            _queue.Writer.TryWrite(job);
            return job;
        }
    }

    /// <summary>Queues a gym measurement of one rule unless it already waits or runs.</summary>
    public WebJob EnqueueGym(WebProject project, string ruleId, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        RequireModelAccess(project);
        lock (_jobs)
        {
            var existing = _jobs.Values.FirstOrDefault(j => j.Active && j.ProjectId == project.Id && j.Kind == "gym" && j.RuleId == ruleId);
            if (existing is not null)
            {
                return existing;
            }

            var job = new WebJob
            {
                Id = Interlocked.Increment(ref _next),
                ProjectId = project.Id,
                Project = project.Name,
                Kind = "gym",
                RuleId = ruleId,
                Repository = "",
                PullRequest = 0,
                Title = "Measure " + ruleId,
                Trigger = ReviewTrigger.Hand,
                StartedBy = by,
            };
            _jobs[job.Id] = job;
            _queue.Writer.TryWrite(job);
            return job;
        }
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
        await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            await RunAsync(job, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task RunAsync(WebJob job, CancellationToken stoppingToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        lock (_jobs)
        {
            if (!job.Active)
            {
                return; // stopped while it waited
            }

            _stops[job.Id] = stop;
            job.State = "running";
            job.Started = DateTimeOffset.UtcNow;
            job.Step = "fetching the pull request";
        }

        var cancel = stop.Token;
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        try
        {
            var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == job.ProjectId, cancel).ConfigureAwait(false)
                ?? throw new InvalidOperationException("the project was deleted");
            var workspace = _workspaces.Open(project, cancel);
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

            var progress = new Progress<ReviewProgress>(p => job.Step = p.Phase == ReviewPhase.Fetching
                ? "fetching the pull request"
                : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"rule {p.Done} of {p.Total}{(p.RuleId is null ? "" : " · " + p.RuleId)}"));
            var review = await Task.Run(() => workspace.Review(job.Repository, job.PullRequest, Version, progress, cancel), cancel).ConfigureAwait(false);
            job.Findings = review.Result.Findings.Count;
            job.State = "done";
            job.Step = review.Result.Errors.Count == 0 ? "done" : $"done with {review.Result.Errors.Count} error(s)";
        }
        catch (Exception) when (job.StoppedBy is not null)
        {
            job.State = "stopped";
            job.Step = "stopped by " + job.StoppedBy;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            job.State = "failed";
            job.Error = ex.Message;
            job.Step = "failed";
            LogFailed(logger, job.Title, job.Project, ex.Message);
        }
        finally
        {
            job.Finished = DateTimeOffset.UtcNow;
            lock (_jobs)
            {
                _stops.TryRemove(job.Id, out _);
            }

            db.AuditEntries.Add(new AuditEntry
            {
                At = DateTimeOffset.UtcNow,
                Who = job.StoppedBy ?? job.StartedBy,
                What = job.Kind == "gym"
                    ? $"measured {job.RuleId} in {job.Project}: {job.State}"
                    : $"review of pull request {job.PullRequest} in {job.Project} ({job.Trigger.ToString().ToLowerInvariant()}): {job.State}",
            });
            await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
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
        foreach (var project in await db.Projects.AsNoTracking().ToListAsync(cancel).ConfigureAwait(false))
        {
            if (Directory.Exists(paths.ProjectFolder(project.Name)))
            {
                var workspace = workspaces.Open(project, cancel);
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
            var open = await Task.Run(() => workspace.OpenPullRequests(), cancel).ConfigureAwait(false);
            foreach (var pullRequest in open.PullRequests.Where(p => !jobs.IsActive(project.Id, p.Repository, p.PullRequest.Id) && workspace.NeedsReview(p)))
            {
                queued.Add(jobs.Enqueue(project, pullRequest.Repository, pullRequest.PullRequest.Id, pullRequest.PullRequest.Title, ReviewTrigger.Schedule, "schedule"));
            }
        }

        return queued;
    }
}
