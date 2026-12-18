using Yade.Core.Cache;

namespace Yade.Application;

/// <summary>The cached repositories listed, with the cache folder.</summary>
public sealed record CacheListing(string Root, IReadOnlyList<CachedRepo> Repositories);

/// <summary>Repository cache: check out, list, prune (spec <c>repo-cache</c>).</summary>
public sealed class CacheService(YadeEnvironment environment)
{
    private readonly YadeEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>Checks the commit out in its worktree and returns the folder.</summary>
    public string Checkout(string? cache, string url, string gitRef, string commit)
    {
        using var lease = _environment.OpenCache(cache).Checkout(url, gitRef, commit);
        return lease.WorkingCopy;
    }

    public CacheListing List(string? cache)
    {
        var layout = _environment.CacheAt(cache);
        return new CacheListing(layout.Root, new CacheMaintenance(layout, _environment.Git).List());
    }

    public PruneResult Prune(string? cache, TimeSpan olderThan, long maxBytes) =>
        new CacheMaintenance(_environment.CacheAt(cache), _environment.Git).Prune(olderThan, maxBytes);
}
