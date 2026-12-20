using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Yaar.Application;
using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>The decisions of one repository of a project in the database of YAAR Web (change unify-finding-decisions): one row
/// per finding, replaced when the decision changes; the audit log keeps the old one. What deciding does is
/// <see cref="FindingDecisions"/>, the workflow of every client.</summary>
/// <param name="team">The decisions the team made elsewhere on a pull request (change share-web-decisions).</param>
public sealed class DbTriageStore(WebDb db, WebProject project, string repository, int number, Func<int, IReadOnlyList<TriageEntry>> team) : ITriageStore
{
    public IReadOnlyList<TriageEntry> Load(int pullRequest) => TriageMatch.Merge(Own(pullRequest), team(pullRequest));

    private List<TriageEntry> Own(int pullRequest) =>
        [.. db.FindingDecisions.AsNoTracking()
            .Where(d => d.ProjectId == project.Id && d.Repository == repository && d.PullRequest == pullRequest && d.HasPlace)
            .AsEnumerable().Select(Entry).OfType<TriageEntry>()];

    public void Record(int pullRequest, TriageEntry entry, TriageEntry? replaced)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var rows = db.FindingDecisions
            .Where(d => d.ProjectId == project.Id && d.Repository == repository && d.PullRequest == pullRequest && d.HasPlace)
            .ToList();
        db.FindingDecisions.RemoveRange(rows.Where(r => Entry(r) is { } old && (old.Id == replaced?.Id || old.SameFinding(entry))));
        db.FindingDecisions.Add(new FindingDecision
        {
            ProjectId = project.Id,
            Repository = repository,
            PullRequest = pullRequest,
            SourceCommit = entry.SourceCommit,
            Number = number,
            RuleId = entry.RuleId,
            File = entry.File,
            Line = entry.Line,
            Occurrence = entry.Occurrence,
            HasPlace = true,
            Decision = TriageState.WordOf(entry.Decision),
            Reason = entry.Reason,
            TestCase = entry.Case,
            By = entry.By ?? "",
            At = entry.At,
            SharedId = entry.Id,
        });
        var word = TriageState.WordOf(entry.Decision);
        db.AuditEntries.Add(new AuditEntry
        {
            At = entry.At,
            Who = entry.By ?? "",
            What = replaced is null
                ? $"{word} finding {number} of pull request {pullRequest} in {project.Name}"
                : $"changed finding {number} of pull request {pullRequest} in {project.Name} from {TriageState.WordOf(replaced.Decision)} by {replaced.By} to {word}: {entry.Reason ?? "no reason"}",
        });
        // One transaction: the new row, the old one and the log.
        db.SaveChanges();
    }

    /// <summary>A row as the workflow reads it; null for a word no version ever wrote.</summary>
    public static TriageEntry? Entry(FindingDecision row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return TriageState.DecisionOf(row.Decision) is { } decision
            ? new TriageEntry(row.SourceCommit, row.RuleId, row.File, row.Line, decision, row.Reason, row.At, row.By, null,
                row.SharedId ?? "row-" + row.Id.ToString(CultureInfo.InvariantCulture), row.Shared, row.TestCase, row.Occurrence)
            : null;
    }
}

/// <summary>Gives decisions stored by number before change unify-finding-decisions the place of their finding, from the saved
/// review of their commit. Runs at every start; a decision whose review is gone stays as history and is tried again.</summary>
public static partial class DecisionPlaces
{
    public static async Task<int> FillAsync(WebDb db, WorkspaceFactory workspaces, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(workspaces);
        var rows = await db.FindingDecisions.Where(d => !d.HasPlace).ToListAsync().ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return 0;
        }

        var projects = await db.Projects.AsNoTracking().ToDictionaryAsync(p => p.Id).ConfigureAwait(false);
        var filled = 0;
        foreach (var group in rows.GroupBy(r => r.ProjectId))
        {
            try
            {
                var workspace = workspaces.Open(projects[group.Key]);
                foreach (var row in group)
                {
                    if (workspace.FindingOf(row.Repository, row.PullRequest, row.SourceCommit, row.Number, row.RuleId) is not { } found)
                    {
                        continue;
                    }

                    (row.File, row.Line, row.Occurrence, row.HasPlace) = (found.Finding.File, found.Finding.Line, found.Occurrence, true);
                    filled++;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException
                or System.Security.Cryptography.CryptographicException)
            {
                // One project that cannot be read must not keep the server from starting.
                LogSkipped(logger, projects[group.Key].Name, ex.Message);
            }
        }

        await db.SaveChangesAsync().ConfigureAwait(false);
        LogFilled(logger, filled, rows.Count);
        return filled;
    }

    [LoggerMessage(Level = Microsoft.Extensions.Logging.LogLevel.Information, Message = "Decisions stored by number: {Filled} of {All} have the place of their finding now")]
    private static partial void LogFilled(ILogger logger, int filled, int all);

    [LoggerMessage(Level = Microsoft.Extensions.Logging.LogLevel.Warning, Message = "Decisions of {Project} keep their number only: {Error}")]
    private static partial void LogSkipped(ILogger logger, string project, string error);
}
