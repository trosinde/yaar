using Yaar.Core.Cache;

namespace Yaar.Core.Tests;

public sealed class CacheMaintenanceTests : IDisposable
{
    private readonly SourceRepo _source = new();
    private readonly TempRoot _cacheRoot = new();
    private readonly CacheLayout _layout;
    private readonly RepoCache _cache;
    private readonly CacheMaintenance _maintenance;

    public CacheMaintenanceTests()
    {
        _layout = new CacheLayout(_cacheRoot.Root);
        _cache = new RepoCache(_layout, new GitRunner());
        _maintenance = new CacheMaintenance(_layout, new GitRunner());
    }

    public void Dispose()
    {
        _source.Dispose();
        _cacheRoot.Dispose();
    }

    private CacheLease Checkout(string commit) => _cache.Checkout(_source.Url, "main", commit);

    private static void LastUsed(CacheLease lease, int daysAgo) =>
        File.SetLastWriteTimeUtc(lease.WorkingCopy + ".last-used", DateTime.UtcNow.AddDays(-daysAgo));

    [Fact]
    public void Old_worktree_is_removed_and_the_clone_stays()
    {
        var lease = Checkout(_source.Commit());
        lease.Dispose();
        LastUsed(lease, 8);

        var result = _maintenance.Prune(TimeSpan.FromDays(7), long.MaxValue);

        Assert.Equal(new[] { $"{lease.Key}/{lease.Commit}" }, result.Removed);
        Assert.True(result.FreedBytes > 0);
        Assert.False(Directory.Exists(lease.WorkingCopy));
        Assert.True(Directory.Exists(_layout.Repo(lease.Key)));
    }

    [Fact]
    public void Worktree_in_use_is_kept()
    {
        using var lease = Checkout(_source.Commit());
        LastUsed(lease, 8);

        var result = _maintenance.Prune(TimeSpan.FromDays(7), 0);

        Assert.Empty(result.Removed);
        Assert.True(Directory.Exists(lease.WorkingCopy));
    }

    [Fact]
    public void In_use_file_of_a_dead_process_is_ignored()
    {
        var lease = Checkout(_source.Commit());
        lease.Dispose();
        LastUsed(lease, 8);
        var stale = lease.WorkingCopy + ".in-use-2147483647-dead";
        File.WriteAllText(stale, "");

        var result = _maintenance.Prune(TimeSpan.FromDays(7), long.MaxValue);

        Assert.Single(result.Removed);
        Assert.False(File.Exists(stale));
    }

    [Fact]
    public void Size_limit_removes_the_least_recently_used_worktree_first()
    {
        var older = Checkout(_source.Commit());
        older.Dispose();
        LastUsed(older, 2);
        var newer = Checkout(_source.Commit());
        newer.Dispose();
        LastUsed(newer, 1);
        var total = CacheFiles.Size(_layout.Root);

        var result = _maintenance.Prune(TimeSpan.FromDays(30), total - 1);

        Assert.Equal(new[] { $"{older.Key}/{older.Commit}" }, result.Removed);
        Assert.True(Directory.Exists(newer.WorkingCopy));
    }

    [Fact]
    public void Size_limit_removes_clones_too_when_worktrees_are_not_enough()
    {
        var lease = Checkout(_source.Commit());
        lease.Dispose();

        var result = _maintenance.Prune(TimeSpan.FromDays(30), 0);

        Assert.Equal(new[] { $"{lease.Key}/{lease.Commit}", lease.Key }, result.Removed);
        Assert.False(Directory.Exists(_layout.Repo(lease.Key)));
        Checkout(lease.Commit).Dispose();
    }

    [Fact]
    public void Size_limit_keeps_the_clone_of_a_worktree_in_use()
    {
        using var lease = Checkout(_source.Commit());

        var result = _maintenance.Prune(TimeSpan.FromDays(30), 0);

        Assert.Empty(result.Removed);
        Assert.True(Directory.Exists(_layout.Repo(lease.Key)));
    }

    [Fact]
    public void Unused_clone_without_worktrees_is_removed()
    {
        var lease = Checkout(_source.Commit());
        lease.Dispose();
        LastUsed(lease, 40);
        File.SetLastWriteTimeUtc(_layout.RepoLastUsed(lease.Key), DateTime.UtcNow.AddDays(-40));

        var result = _maintenance.Prune(TimeSpan.FromDays(7), long.MaxValue);

        Assert.Equal(new[] { $"{lease.Key}/{lease.Commit}", lease.Key }, result.Removed);
        Assert.False(Directory.Exists(_layout.Repo(lease.Key)));
    }

    [Fact]
    public void List_shows_one_line_per_repository()
    {
        Checkout(_source.Commit()).Dispose();
        Checkout(_source.Commit()).Dispose();

        var repo = Assert.Single(_maintenance.List());

        Assert.Equal(2, repo.Worktrees);
        Assert.True(repo.Bytes > 0);
        Assert.Equal(DateTime.UtcNow.Date, repo.LastUsedUtc.Date);
    }
}
