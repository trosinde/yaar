using System.Globalization;

namespace Yaar.Core.Cache;

/// <summary>One repository in the cache.</summary>
public sealed record CachedRepo(string Key, long Bytes, int Worktrees, DateTime LastUsedUtc);

/// <summary>What a prune removed: <c>&lt;key&gt;/&lt;commit&gt;</c> per worktree, <c>&lt;key&gt;</c> per clone.</summary>
public sealed record PruneResult(IReadOnlyList<string> Removed, long FreedBytes);

/// <summary>Lists and cleans up the cache (design D5). Never removes a worktree in use.</summary>
public sealed class CacheMaintenance(CacheLayout layout, GitRunner git, TimeProvider? time = null)
{
    /// <summary>A clone without worktrees is removed when it was not used for this long.</summary>
    public static readonly TimeSpan RepoMaxAge = TimeSpan.FromDays(30);

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromMinutes(5);

    public IReadOnlyList<CachedRepo> List()
    {
        if (!Directory.Exists(layout.Repos))
        {
            return [];
        }

        return Directory.EnumerateDirectories(layout.Repos, "*.git")
            .Select(dir => Path.GetFileName(dir)[..^4])
            .Order(StringComparer.Ordinal)
            .Select(key => new CachedRepo(
                key,
                CacheFiles.Size(layout.Repo(key)) + CacheFiles.Size(layout.WorktreeFolder(key)),
                Worktrees(key).Count(),
                RepoLastUsed(key)))
            .ToList();
    }

    /// <summary>Removes worktrees older than <paramref name="olderThan"/> and clones without worktrees unused for
    /// <see cref="RepoMaxAge"/>; then, until the cache is at most <paramref name="maxBytes"/>, the least recently used worktrees
    /// and after them the least recently used clones without one (change fix-cache-limits: a clone fills with file contents
    /// over time and is often the larger part). What is in use stays.</summary>
    public PruneResult Prune(TimeSpan olderThan, long maxBytes)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var removed = new List<string>();
        long freed = 0;

        List<Worktree> candidates = Directory.Exists(layout.Repos)
            ? Directory.EnumerateDirectories(layout.Repos, "*.git").Select(d => Path.GetFileName(d)[..^4])
                .SelectMany(Worktrees)
                .Where(w => !w.InUse)
                .OrderBy(w => w.LastUsedUtc)
                .ToList()
            : [];

        foreach (var worktree in candidates.Where(w => now - w.LastUsedUtc > olderThan).ToList())
        {
            freed += Remove(worktree, removed);
            candidates.Remove(worktree);
        }

        foreach (var repo in List().Where(r => r.Worktrees == 0 && now - r.LastUsedUtc > RepoMaxAge))
        {
            freed += Remove(repo, removed);
        }

        var total = CacheFiles.Size(layout.Root);
        foreach (var worktree in candidates)
        {
            if (total <= maxBytes)
            {
                break;
            }

            var size = Remove(worktree, removed);
            total -= size;
            freed += size;
        }

        foreach (var repo in total > maxBytes ? List().Where(r => r.Worktrees == 0).OrderBy(r => r.LastUsedUtc) : Enumerable.Empty<CachedRepo>())
        {
            if (total <= maxBytes)
            {
                break;
            }

            var size = Remove(repo, removed);
            total -= size;
            freed += size;
        }

        return new PruneResult(removed, freed);
    }

    private sealed record Worktree(string Key, string Commit, string Folder, DateTime LastUsedUtc, bool InUse);

    private IEnumerable<Worktree> Worktrees(string key)
    {
        var folder = layout.WorktreeFolder(key);
        if (!Directory.Exists(folder))
        {
            yield break;
        }

        foreach (var dir in Directory.EnumerateDirectories(folder))
        {
            var lastUsed = dir + ".last-used";
            yield return new Worktree(
                key,
                Path.GetFileName(dir),
                dir,
                File.Exists(lastUsed) ? File.GetLastWriteTimeUtc(lastUsed) : Directory.GetLastWriteTimeUtc(dir),
                InUse(dir));
        }
    }

    private static bool InUse(string worktree) =>
        Directory.EnumerateFiles(Path.GetDirectoryName(worktree)!, Path.GetFileName(worktree) + CacheFiles.InUseMarker + "*")
            .Any(CacheFiles.IsAlive);

    private DateTime RepoLastUsed(string key) => File.Exists(layout.RepoLastUsed(key))
        ? File.GetLastWriteTimeUtc(layout.RepoLastUsed(key))
        : Directory.GetLastWriteTimeUtc(layout.Repo(key));

    /// <summary>Removes a clone under the repository lock unless it got a worktree meanwhile; returns the bytes freed.</summary>
    private long Remove(CachedRepo repo, List<string> removed)
    {
        using (CacheFiles.Lock(layout, repo.Key, LockTimeout))
        {
            if (Worktrees(repo.Key).Any())
            {
                return 0;
            }

            CacheFiles.DeleteDirectory(layout.Repo(repo.Key));
            CacheFiles.DeleteFile(layout.RepoLastUsed(repo.Key));
            removed.Add(repo.Key);
            return repo.Bytes;
        }
    }

    /// <summary>Deletes a folder with everything in it, also read-only files as git writes them on Windows.</summary>
    public static void DeleteFolder(string folder) => CacheFiles.DeleteDirectory(folder);

    /// <summary>Removes one worktree under the repository lock unless it came into use; returns the bytes freed.</summary>
    private long Remove(Worktree worktree, List<string> removed)
    {
        using (CacheFiles.Lock(layout, worktree.Key, LockTimeout))
        {
            if (InUse(worktree.Folder))
            {
                return 0;
            }

            var size = CacheFiles.Size(worktree.Folder);
            var bare = layout.Repo(worktree.Key);
            git.Run(bare, "worktree", "remove", "--force", worktree.Folder);
            CacheFiles.DeleteDirectory(worktree.Folder);
            git.Run(bare, "worktree", "prune");
            CacheFiles.DeleteFile(worktree.Folder + ".last-used");
            foreach (var stale in Directory.EnumerateFiles(layout.WorktreeFolder(worktree.Key),
                         worktree.Commit + CacheFiles.InUseMarker + "*").ToList())
            {
                CacheFiles.DeleteFile(stale);
            }

            removed.Add(string.Create(CultureInfo.InvariantCulture, $"{worktree.Key}/{worktree.Commit}"));
            return size;
        }
    }
}
