using System.Collections.Concurrent;
using Yade.Core.Cache;

namespace Yade.Core.Tests;

public sealed class RepoCacheTests : IDisposable
{
    private readonly SourceRepo _source = new();
    private readonly TempRoot _cacheRoot = new();
    private readonly ConcurrentQueue<string> _commands = new();
    private readonly RepoCache _cache;

    public RepoCacheTests() =>
        _cache = new RepoCache(new CacheLayout(_cacheRoot.Root), new GitRunner(a => _commands.Enqueue(string.Join(' ', a))));

    public void Dispose()
    {
        _source.Dispose();
        _cacheRoot.Dispose();
    }

    private int Count(string command) => _commands.Count(c => c.StartsWith(command, StringComparison.Ordinal));

    [Fact]
    public void First_checkout_clones_once_and_returns_the_commit()
    {
        var commit = _source.Commit();

        using var lease = _cache.Checkout(_source.Url, "main", commit);

        Assert.Equal("change 1", File.ReadAllText(Path.Join(lease.WorkingCopy, "file.txt")));
        Assert.Equal(commit, lease.Commit);
        Assert.Equal(1, Count("clone"));
        Assert.Equal(0, Count("fetch"));
    }

    [Fact]
    public void Known_commit_is_not_fetched_again()
    {
        var commit = _source.Commit();
        string first;
        using (var lease = _cache.Checkout(_source.Url, "main", commit))
        {
            first = lease.WorkingCopy;
        }

        _commands.Clear();
        using var again = _cache.Checkout(_source.Url, "main", commit);

        Assert.Equal(first, again.WorkingCopy);
        Assert.Equal(0, Count("clone"));
        Assert.Equal(0, Count("fetch"));
        Assert.Equal(0, Count("worktree add"));
    }

    [Fact]
    public void New_commit_is_fetched_without_a_second_clone()
    {
        _cache.Checkout(_source.Url, "main", _source.Commit()).Dispose();
        var second = _source.Commit();
        _commands.Clear();

        using var lease = _cache.Checkout(_source.Url, "main", second);

        Assert.Equal("change 2", File.ReadAllText(Path.Join(lease.WorkingCopy, "file.txt")));
        Assert.Equal(0, Count("clone"));
        Assert.Equal(1, Count("fetch --quiet origin main"));
        Assert.Single(Directory.GetDirectories(Path.Join(_cacheRoot.Root, "repos"), "*.git"));
        Assert.Equal(2, Directory.GetDirectories(Path.Join(_cacheRoot.Root, "worktrees", lease.Key)).Length);
    }

    [Fact]
    public void Unknown_commit_fails_with_the_ref()
    {
        _source.Commit();
        var unknown = new string('0', 40);

        var error = Assert.Throws<InvalidOperationException>(() => _cache.Checkout(_source.Url, "main", unknown));

        Assert.Equal($"commit {unknown} not found in main", error.Message);
    }

    [Fact]
    public async Task Five_runs_share_one_worktree()
    {
        var commit = _source.Commit();

        var leases = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => _cache.Checkout(_source.Url, "main", commit))));
        try
        {
            Assert.Single(leases.Select(l => l.WorkingCopy).Distinct());
            Assert.Equal(1, Count("clone"));
            Assert.Equal(1, Count("worktree add"));
            Assert.Equal(0, Count("fetch"));
        }
        finally
        {
            foreach (var lease in leases)
            {
                lease.Dispose();
            }
        }
    }

    [Fact]
    public void Url_with_credentials_is_rejected()
    {
        var error = Assert.Throws<ArgumentException>(() => _cache.Checkout("https://user:secret@dev.example.local/org/repo", "main", new string('a', 40)));

        Assert.StartsWith(RepoCache.CredentialsMessage, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
        Assert.Empty(_commands);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_cacheRoot.Root));
    }

    [Theory]
    [InlineData("main", "abc")]
    [InlineData("--upload-pack=x", "0000000000000000000000000000000000000000")]
    [InlineData("main branch", "0000000000000000000000000000000000000000")]
    public void Invalid_ref_or_commit_is_rejected(string gitRef, string commit)
    {
        Assert.Throws<ArgumentException>(() => _cache.Checkout(_source.Url, gitRef, commit));
        Assert.Empty(_commands);
    }

    [Theory]
    [InlineData("https://dev.example.local/org/repo")]
    [InlineData("ssh://git@dev.example.local/org/repo")]
    [InlineData("file:///tmp/repo")]
    public void Supported_urls_are_accepted(string url) => Assert.NotNull(RepoCache.ParseUrl(url));

    [Theory]
    [InlineData("http://dev.example.local/org/repo")]
    [InlineData("https://token@dev.example.local/org/repo")]
    [InlineData("ssh://git:pw@dev.example.local/org/repo")]
    [InlineData("org/repo")]
    public void Unsupported_urls_are_rejected(string url) => Assert.Throws<ArgumentException>(() => RepoCache.ParseUrl(url));
}
