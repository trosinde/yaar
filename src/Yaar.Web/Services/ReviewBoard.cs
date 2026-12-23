using Microsoft.EntityFrameworkCore;
using Yaar.Application;
using Yaar.Core.Review;
using Yaar.Web.Data;

namespace Yaar.Web.Services;

/// <summary>A pull request on the page "Open pull requests": its last review and how many findings are decided.</summary>
public sealed record BoardRow(int Index, string Repository, PullRequestInfo PullRequest, SavedReviewInfo? Review, bool Current, int Findings, int Decided, bool Active);

/// <summary>A finding with what counts for it, null while it is open. <paramref name="Key"/> says which finding it is, whatever
/// its number: the page sends it back with the decision.</summary>
public sealed record BoardFinding(ReviewFinding Finding, TriageState? State, string Key)
{
    /// <summary>The other places of its group, each with the key that decides it alone (change add-finding-groups).</summary>
    public IReadOnlyList<BoardFinding> Others { get; init; } = [];

    /// <summary>What the places have in common; null for a finding of its own.</summary>
    public string? Cause { get; init; }
}

/// <summary>The review pages of one project (change add-web-review): open pull requests with their saved reviews,
/// findings with their decisions. Reads the saved reviews from the project folder and the decisions from the
/// database; deciding is the workflow of <see cref="FindingDecisions"/> in the application layer.</summary>
public sealed class ReviewBoard(DbContextOptions<WebDb> options, WorkspaceFactory workspaces, ReviewJobs jobs, DecisionSharing sharing)
{
    private readonly WorkspaceFactory _workspaces = workspaces ?? throw new ArgumentNullException(nameof(workspaces));
    /// <summary>Every read and write here has a context of its own: this service works on other threads, while the frame of the page uses
    /// the context of the request (change fix-web-findings-race).</summary>
    private readonly DbContextOptions<WebDb> _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly DecisionSharing _sharing = sharing ?? throw new ArgumentNullException(nameof(sharing));
    private readonly ReviewJobs _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));

    /// <summary>Open pull requests of every code repository of the project, with their review state.</summary>
    public async Task<(IReadOnlyList<BoardRow> Rows, IReadOnlyList<string> Problems)> OpenAsync(WebProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var workspace = _workspaces.Open(project);
        var (open, problems) = await Task.Run(() => workspace.OpenPullRequests()).ConfigureAwait(false);
        var saved = workspace.SavedReviews(await DecisionsAsync(project, workspace).ConfigureAwait(false));
        var repositories = workspace.CodeRepositories;
        var rows = open.Select(p =>
        {
            var review = saved.FirstOrDefault(s => s.Repository == p.Repository && s.PullRequest == p.PullRequest.Id);
            var current = ReviewSchedule.IsCurrent(review?.SourceCommit, p.PullRequest);
            return new BoardRow(IndexOf(repositories, p.Repository), p.Repository, p.PullRequest, review, current, review?.Findings ?? 0, review?.Decided ?? 0,
                _jobs.IsActive(project.Id, p.Repository, p.PullRequest.Id));
        }).ToList();
        return (rows, problems);
    }

    /// <summary>The index of a code repository in the address of the findings.</summary>
    public int IndexOf(WebProject project, string repository) => IndexOf(_workspaces.Open(project).CodeRepositories, repository);

    /// <summary>Saved reviews of the project, newest first, with decided counts.</summary>
    public async Task<IReadOnlyList<(int Index, SavedReviewInfo Review, int Decided)>> SavedAsync(WebProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var workspace = _workspaces.Open(project);
        return workspace.SavedReviews(await DecisionsAsync(project, workspace).ConfigureAwait(false))
            .Select(r => (IndexOf(workspace.CodeRepositories, r.Repository), r, r.Decided))
            .ToList();
    }

    /// <summary>The decisions of the project, read once, by repository and pull request.</summary>
    private async Task<Func<string, int, IReadOnlyList<TriageEntry>>> DecisionsAsync(WebProject project, ProjectWorkspace workspace)
    {
        _sharing.Look(project.Id);
        await using var own = new WebDb(_options);
        var rows = await own.FindingDecisions.AsNoTracking().Where(d => d.ProjectId == project.Id && d.HasPlace).ToListAsync().ConfigureAwait(false);
        var entries = rows.ToLookup(d => (d.Repository, d.PullRequest), DbTriageStore.Entry);
        return (repository, pullRequest) => TriageMatch.Merge([.. entries[(repository, pullRequest)].OfType<TriageEntry>()], workspace.TeamDecisions(repository, pullRequest));
    }

    /// <summary>Findings of the project that nobody decided yet, for To do.</summary>
    public async Task<int> UndecidedAsync(WebProject project)
    {
        var saved = await SavedAsync(project).ConfigureAwait(false);
        return saved.Sum(s => Math.Max(0, s.Review.Findings - s.Decided));
    }

    /// <summary>The saved review of a pull request with what counts for its findings, as <paramref name="by"/> sees it, or null.</summary>
    public async Task<(ReviewResult Review, IReadOnlyList<BoardFinding> Findings)?> FindingsAsync(WebProject project, string repository, int pullRequest, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        _sharing.Look(project.Id);
        var workspace = _workspaces.Open(project);
        var items = await ItemsAsync(workspace, project, repository, pullRequest, by).ConfigureAwait(false);
        return items is { } found
            ? (found.Review, [.. found.Items.Select(i => new BoardFinding(i.Finding, i.State, TriageMatch.KeyOf(i))
            {
                Others = [.. i.Others.Select(o => new BoardFinding(o.Finding, o.State, TriageMatch.KeyOf(o)))],
                Cause = i.Cause,
            })])
            : null;
    }

    /// <summary>Posts a finding, marks it as wrong or skips it, also when it was decided before. <paramref name="key"/> is the
    /// finding the person saw: a review that ran again meanwhile may have given its number to another one. With
    /// <paramref name="change"/> the person saw the decision that is there. Returns an error, or null and what happened.</summary>
    public async Task<(string? Error, string? Done)> DecideAsync(WebProject project, string repository, int pullRequest, string key, TriageDecision decision,
        string? reason, bool change, string by)
    {
        ArgumentNullException.ThrowIfNull(project);
        var workspace = _workspaces.Open(project);
        var found = await ItemsAsync(workspace, project, repository, pullRequest, by).ConfigureAwait(false);
        // The key of an item is its whole group; the key of a place decides this place alone (change add-finding-groups).
        var item = found?.Items.FirstOrDefault(i => TriageMatch.KeyOf(i) == key)
            ?? found?.Items.SelectMany(i => i.Others).FirstOrDefault(o => TriageMatch.KeyOf(o) == key);
        if (item is null)
        {
            return ("The pull request was reviewed again meanwhile and this finding is not in the last review any more. Look at the findings again.", null);
        }

        var why = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (decision == TriageDecision.Wrong && why is null)
        {
            return ("Say why the finding is wrong; without a reason it is not stored.", null);
        }

        if (change && why is null && item.State is { ByOther: true } other && other.Latest.Decision != decision)
        {
            return ($"Say why you change the decision of {other.Latest.By}; without a reason nothing changes.", null);
        }

        try
        {
            var outcome = await Task.Run(() =>
            {
                using var own = new WebDb(_options);
                return workspace.Decide(repository, change ? item : item with { State = null, Others = [.. item.Others.Select(o => o with { State = null })] }, decision, why,
                    new DbTriageStore(own, project, repository, item.Finding.Number, pr => workspace.TeamDecisions(repository, pr)), by);
            }).ConfigureAwait(false);
            _sharing.Look(project.Id, now: true);
            return (null, outcome.Text);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or HttpRequestException or IOException or TaskCanceledException)
        {
            return (ex.Message, null);
        }
        catch (DbUpdateException)
        {
            return ("The decision could not be stored. Open the findings again: a comment that was posted counts as posted.", null);
        }
    }

    private async Task<(ReviewResult Review, IReadOnlyList<QueueItem> Items)?> ItemsAsync(ProjectWorkspace workspace, WebProject project, string repository,
        int pullRequest, string by)
    {
        return await Task.Run<(ReviewResult, IReadOnlyList<QueueItem>)?>(() =>
        {
            using var own = new WebDb(_options);
            var review = workspace.Load(repository, pullRequest);
            return workspace.Findings(review, repository, new DbTriageStore(own, project, repository, 0, pr => workspace.TeamDecisions(repository, pr)), by) is { } items ? (review!, items) : null;
        }).ConfigureAwait(false);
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
