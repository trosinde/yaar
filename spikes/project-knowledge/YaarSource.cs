using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Cache;
using Yaar.Core.Review;

namespace Yaar.Spike.Knowledge;

/// <summary>Azure DevOps and the repository cache as YAAR uses them. Reads only.</summary>
internal sealed class YaarSource(YaarEnvironment environment, Project project, Action<string> log) : IPullRequestSource
{
    private readonly ReviewWorkflow _workflow = new(environment, project);
    private readonly RepoCache _cache = environment.OpenCache(null, log);

    public GitRunner Git => environment.Git;

    public IReadOnlyList<CompletedPullRequest> Completed(DateTimeOffset from, DateTimeOffset to) => [.. _workflow.Completed(from).Where(p => p.Closed <= to)];

    public IReadOnlyList<PullRequestThread> Threads(int pullRequest) => _workflow.Threads(pullRequest);

    public string Repository(PullRequestInfo pullRequest)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);
        var url = pullRequest.CloneUrl;
        _cache.EnsureCommit(url, pullRequest.TargetRef, pullRequest.TargetCommit);
        // The source branch is usually deleted after the merge. Its last commit is then reached over the target branch (merge commit), the
        // commit itself, or the merge ref Azure DevOps keeps per pull request.
        var ways = (string[])[pullRequest.TargetRef, pullRequest.SourceCommit, $"refs/pull/{pullRequest.Id}/merge", pullRequest.SourceRef];
        InvalidOperationException? last = null;
        foreach (var way in ways)
        {
            try
            {
                _cache.EnsureCommit(url, way, pullRequest.SourceCommit);
                return _cache.ClonePath(url);
            }
            catch (InvalidOperationException ex)
            {
                last = ex;
            }
        }

        throw last!;
    }

    public void Dispose() => _workflow.Dispose();
}
