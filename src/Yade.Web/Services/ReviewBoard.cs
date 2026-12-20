using Microsoft.EntityFrameworkCore;
using Yade.Application;
using Yade.Core.Review;
using Yade.Web.Data;

namespace Yade.Web.Services;

/// <summary>A pull request on the page "Open pull requests": its last review and how many findings are decided.</summary>
public sealed record BoardRow(int Index, string Repository, PullRequestInfo PullRequest, SavedReviewInfo? Review, bool Current, int Findings, int Decided, bool Active);

/// <summary>A finding with what was decided about it.</summary>
public sealed record BoardFinding(ReviewFinding Finding, FindingDecision? Decision);

/// <summary>The review pages of one project (change add-web-review): open pull requests with their saved reviews,
/// findings with their decisions, posting, false positives. Reads the saved reviews from the project folder and the
/// decisions from the database.</summary>
public sealed class ReviewBoard(WebDb db, WorkspaceFactory workspaces, ReviewJobs jobs)
{
    private readonly WebDb _db = db ?? throw new ArgumentNullException(nameof(db));
    private readonly WorkspaceFactory _workspaces = workspaces ?? throw new ArgumentNullException(nameof(workspaces));
    private readonly ReviewJobs _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));

    /// <summary>Open pull requests of every code repository of the project, with their review state.</summary>
    public async Task<(IReadOnlyList<BoardRow> Rows, IReadOnlyList<string> Problems)> OpenAsync(WebProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var workspace = _workspaces.Open(project);
        var (open, problems) = await Task.Run(() => workspace.OpenPullRequests()).ConfigureAwait(false);
        var saved = workspace.SavedReviews();
        var decisions = await _db.FindingDecisions.AsNoTracking().Where(d => d.ProjectId == project.Id).ToListAsync().ConfigureAwait(false);
        var repositories = workspace.CodeRepositories;
        var rows = open.Select(p =>
        {
            var review = saved.FirstOrDefault(s => s.Repository == p.Repository && s.PullRequest == p.PullRequest.Id);
            var current = review is not null && string.Equals(review.SourceCommit, p.PullRequest.SourceCommit, StringComparison.OrdinalIgnoreCase);
            var findings = review is null ? 0 : review.Critical + review.Major + review.Minor;
            var decided = review is null ? 0 : decisions.Count(d => d.Repository == p.Repository && d.PullRequest == p.PullRequest.Id && d.SourceCommit == review.SourceCommit);
            return new BoardRow(IndexOf(repositories, p.Repository), p.Repository, p.PullRequest, review, current, findings, decided,
                _jobs.IsActive(project.Id, p.Repository, p.PullRequest.Id));
        }).ToList();
        return (rows, problems);
    }

    /// <summary>Saved reviews of the project, newest first, with decided counts.</summary>
    public async Task<IReadOnlyList<(int Index, SavedReviewInfo Review, int Decided)>> SavedAsync(WebProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var workspace = _workspaces.Open(project);
        var decisions = await _db.FindingDecisions.AsNoTracking().Where(d => d.ProjectId == project.Id).ToListAsync().ConfigureAwait(false);
        return workspace.SavedReviews()
            .Select(r => (IndexOf(workspace.CodeRepositories, r.Repository), r,
                decisions.Count(d => d.Repository == r.Repository && d.PullRequest == r.PullRequest && d.SourceCommit == r.SourceCommit)))
            .ToList();
    }

    /// <summary>Findings of the project that nobody decided yet, for To do.</summary>
    public async Task<int> UndecidedAsync(WebProject project)
    {
        var saved = await SavedAsync(project).ConfigureAwait(false);
        return saved.Sum(s => Math.Max(0, s.Review.Critical + s.Review.Major + s.Review.Minor - s.Decided));
    }

    /// <summary>The saved review of a pull request with the decisions about its findings, or null.</summary>
    public async Task<(ReviewResult Review, IReadOnlyList<BoardFinding> Findings)?> FindingsAsync(WebProject project, string repository, int pullRequest)
    {
        ArgumentNullException.ThrowIfNull(project);
        var review = _workspaces.Open(project).Load(repository, pullRequest);
        if (review is null)
        {
            return null;
        }

        var decisions = await _db.FindingDecisions.AsNoTracking()
            .Where(d => d.ProjectId == project.Id && d.Repository == repository && d.PullRequest == pullRequest && d.SourceCommit == review.SourceCommit)
            .ToListAsync().ConfigureAwait(false);
        IReadOnlyList<BoardFinding> findings = [.. review.Findings.Select(f => new BoardFinding(f, decisions.FirstOrDefault(d => d.Number == f.Number)))];
        return (review, findings);
    }

    /// <summary>Posts, marks as wrong (a test case in the rule folder) or skips one finding, and stores the decision.</summary>
    public async Task<string?> DecideAsync(WebProject project, string repository, int pullRequest, int number, string decision, string? reason, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        var found = await FindingsAsync(project, repository, pullRequest).ConfigureAwait(false);
        if (found is not { } review || review.Findings.FirstOrDefault(f => f.Finding.Number == number) is not { } finding)
        {
            return "This finding is not in the last review any more.";
        }

        if (finding.Decision is not null)
        {
            return $"Finding {number} is decided already: {finding.Decision.Decision}.";
        }

        var workspace = _workspaces.Open(project);
        try
        {
            switch (decision)
            {
                case "posted":
                    await Task.Run(() => workspace.Post(repository, pullRequest, [number])).ConfigureAwait(false);
                    break;
                case "wrong":
                    if (string.IsNullOrWhiteSpace(reason))
                    {
                        return "Say why the finding is wrong; without a reason it is not stored.";
                    }

                    await Task.Run(() => workspace.FalsePositive(repository, pullRequest, number, reason.Trim())).ConfigureAwait(false);
                    break;
                case "skipped":
                    break;
                default:
                    return "Unknown decision.";
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or HttpRequestException or IOException)
        {
            return ex.Message;
        }

        _db.FindingDecisions.Add(new FindingDecision
        {
            ProjectId = project.Id,
            Repository = repository,
            PullRequest = pullRequest,
            SourceCommit = review.Review.SourceCommit,
            Number = number,
            RuleId = finding.Finding.RuleId,
            Decision = decision,
            Reason = decision == "wrong" ? reason?.Trim() : null,
            By = by,
            At = DateTimeOffset.UtcNow,
        });
        _db.AuditEntries.Add(new AuditEntry { At = DateTimeOffset.UtcNow, Who = by, What = $"{decision} finding {number} of pull request {pullRequest} in {project.Name}" });
        await _db.SaveChangesAsync().ConfigureAwait(false);
        return null;
    }

    /// <summary>The code repository of an index of the project's list, or null.</summary>
    public static string? Repository(WebProject project, int index)
    {
        ArgumentNullException.ThrowIfNull(project);
        var list = ProjectStore.Lines(project.CodeRepositories);
        return index >= 0 && index < list.Count ? list[index] : null;
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] == value)
            {
                return i;
            }
        }

        return -1;
    }
}
