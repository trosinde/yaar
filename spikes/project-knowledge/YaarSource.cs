using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Cache;
using Yaar.Core.Review;

namespace Yaar.Spike.Knowledge;

/// <summary>Azure DevOps and git as YAAR uses them. Reads only. Git comes from YAAR's repository cache – the clone its reviews use, without
/// file contents – or from a clone the owner names; then nothing is cloned, and only single commits that are missing are fetched.</summary>
internal sealed class YaarSource(YaarEnvironment environment, Project project, Action<string> log, string? localRepository = null, bool noFetch = false) : IPullRequestSource
{
    private readonly ReviewWorkflow _workflow = new(environment, project);
    private RepoCache? _cache;

    public GitRunner Git => environment.Git;

    /// <summary>Says in one line where git reads from, and whether a first use would clone.</summary>
    public static string Describe(YaarEnvironment environment, Project project, string? localRepository, bool noFetch)
    {
        if (localRepository is not null)
        {
            return $"Git: your clone {localRepository}; nothing is cloned{(noFetch ? ", nothing is fetched" : ", only single commits that are missing are fetched")}.";
        }

        try
        {
            var cache = environment.OpenCache(null).ClonePath(project.Repository);
            return Directory.Exists(cache)
                ? $"Git: YAAR's repository cache {cache}; it exists, nothing is cloned, only commits that are missing are fetched."
                : $"Git: YAAR's repository cache {cache} does not exist yet; the first step would clone the history without file contents. To avoid that, pass --repo <folder of your clone>.";
        }
        catch (ArgumentException ex)
        {
            return "Git: " + ex.Message;
        }
    }

    public IReadOnlyList<CompletedPullRequest> Completed(DateTimeOffset from, DateTimeOffset to) => [.. _workflow.Completed(from).Where(p => p.Closed <= to)];

    public IReadOnlyList<PullRequestThread> Threads(int pullRequest) => _workflow.Threads(pullRequest);

    public string Repository(PullRequestInfo pullRequest)
    {
        ArgumentNullException.ThrowIfNull(pullRequest);
        var url = pullRequest.CloneUrl;
        // The source branch is usually deleted after the merge. Its last commit is then reached as the commit itself, over the merge ref Azure
        // DevOps keeps per pull request, or over the target branch (merge commit).
        var ways = (string[])[pullRequest.SourceCommit, $"refs/pull/{pullRequest.Id}/merge", pullRequest.TargetRef, pullRequest.SourceRef];
        return localRepository is null ? Cached(pullRequest, url, ways) : Local(pullRequest, url, ways);
    }

    private string Cached(PullRequestInfo pullRequest, string url, string[] ways)
    {
        _cache ??= environment.OpenCache(null, log);
        _cache.EnsureCommit(url, pullRequest.TargetRef, pullRequest.TargetCommit);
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

    private string Local(PullRequestInfo pullRequest, string url, string[] ways)
    {
        var folder = Path.GetFullPath(localRepository!);
        if (!Git.Run(folder, "rev-parse", "--git-dir").Succeeded)
        {
            throw new InvalidOperationException($"{folder} is no git repository");
        }

        bool Has(string commit) => Git.Run(folder, "cat-file", "-e", commit + "^{commit}").Succeeded;
        foreach (var (commit, tries) in ((string, string[])[])[(pullRequest.TargetCommit, [pullRequest.TargetCommit, pullRequest.TargetRef]), (pullRequest.SourceCommit, ways)])
        {
            foreach (var way in tries.TakeWhile(_ => !Has(commit) && !noFetch))
            {
                // Objects only: no branch, no tag and no FETCH_HEAD of the clone changes.
                Git.Run(folder, "fetch", "--quiet", "--no-tags", "--no-write-fetch-head", url, way);
            }

            if (!Has(commit))
            {
                throw new InvalidOperationException($"commit {commit[..Math.Min(10, commit.Length)]} is not in {folder}{(noFetch ? " (--no-fetch)" : " and could not be fetched")}");
            }
        }

        return folder;
    }

    public void Dispose() => _workflow.Dispose();
}
