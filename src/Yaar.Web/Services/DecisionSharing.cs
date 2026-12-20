using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Yaar.Application;
using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>Shares the decisions of YAAR Web with the managers of the team and the other way round (change share-web-decisions), through the
/// branch <c>yaar-stats</c> of the rule repository. Works in the background: a decision counts here at once, and a rule repository that does
/// not answer holds no page.</summary>
public sealed partial class DecisionSharing(IServiceScopeFactory scopes, WorkspaceFactory workspaces, TimeProvider time, ILogger<DecisionSharing> logger) : BackgroundService
{
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(1);

    private readonly Channel<int> _wanted = Channel.CreateUnbounded<int>();
    private readonly ConcurrentDictionary<int, DateTimeOffset> _synced = new();
    private readonly ConcurrentDictionary<int, string> _problems = new();

    /// <summary>Somebody looks at findings of the project: the decisions of the team are read again when that is a minute ago. With
    /// <paramref name="now"/> in any case, after a decision here.</summary>
    public void Look(int projectId, bool now = false)
    {
        if (now || !_synced.TryGetValue(projectId, out var last) || ReviewSchedule.IsDue(last, time.GetUtcNow(), Fresh))
        {
            _synced[projectId] = time.GetUtcNow();
            _wanted.Writer.TryWrite(projectId);
        }
    }

    /// <summary>Why the decisions of the project could not be shared, or null.</summary>
    public string? ProblemOf(int projectId) => _problems.GetValueOrDefault(projectId);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await QueueWaitingAsync(stoppingToken).ConfigureAwait(false);
            await foreach (var projectId in _wanted.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                await SyncAsync(projectId, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The server stops; what is not shared yet goes with the next look.
        }
    }

    /// <summary>Projects with decisions that are not on the branch, also those from before they were shared.</summary>
    private async Task QueueWaitingAsync(CancellationToken cancel)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        foreach (var projectId in await db.FindingDecisions.Where(d => d.HasPlace && !d.Shared).Select(d => d.ProjectId).Distinct().ToListAsync(cancel).ConfigureAwait(false))
        {
            Look(projectId);
        }
    }

    /// <summary>Pushes the decisions of the project that are not on the branch yet and reads those of the team. Never throws for a rule
    /// repository that does not answer: the problem is shown, the decisions wait.</summary>
    public async Task SyncAsync(int projectId, CancellationToken cancel)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDb>();
        if (await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, cancel).ConfigureAwait(false) is not { } project)
        {
            return;
        }

        try
        {
            var workspace = workspaces.Open(project, cancel);
            foreach (var repository in workspace.CodeRepositories)
            {
                var rows = await db.FindingDecisions.Where(d => d.ProjectId == projectId && d.Repository == repository && d.HasPlace && !d.Shared)
                    .ToListAsync(cancel).ConfigureAwait(false);
                foreach (var row in rows)
                {
                    row.SharedId ??= TriageRecord.NewId();
                }

                // The ids first: a push whose answer is lost must not put the same decision there twice.
                await db.SaveChangesAsync(cancel).ConfigureAwait(false);
                var own = rows.Select(r => (r.PullRequest, Entry: DbTriageStore.Entry(r))).Where(r => r.Entry is not null).Select(r => (r.PullRequest, r.Entry!)).ToList();
                if (await Task.Run(() => workspace.SyncDecisions(repository, own), cancel).ConfigureAwait(false))
                {
                    rows.ForEach(r => r.Shared = true);
                    await db.SaveChangesAsync(cancel).ConfigureAwait(false);
                }
            }

            _problems.TryRemove(projectId, out _);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Somebody changed the decision in this moment: the new one goes now, and the newest counts.
            Look(projectId, now: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException or DbUpdateException)
        {
            _problems[projectId] = ex.Message;
            LogNotShared(logger, project.Name, ex.Message);
        }
    }

    [LoggerMessage(Level = Microsoft.Extensions.Logging.LogLevel.Warning, Message = "Decisions of {Project} are not shared yet: {Error}")]
    private static partial void LogNotShared(ILogger logger, string project, string error);
}
