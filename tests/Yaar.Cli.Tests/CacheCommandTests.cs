using System.Globalization;
using Yaar.Core.Cache;

namespace Yaar.Cli.Tests;

public sealed class CacheCommandTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _source;
    private readonly string _cache;
    private readonly GitRunner _git = new();

    public CacheCommandTests()
    {
        _source = Path.Join(_temp, "source");
        _cache = Path.Join(_temp, "cache");
        Directory.CreateDirectory(_source);
        _git.Check(_source, "init", "--quiet", "-b", "main");
        _git.Check(_source, "config", "user.name", "YAAR Test");
        _git.Check(_source, "config", "user.email", "test@example.local");
        _git.Check(_source, "config", "commit.gpgsign", "false");
    }

    public void Dispose()
    {
        foreach (var file in new DirectoryInfo(_temp).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(_temp, recursive: true);
    }

    private string Url => new Uri(_source).AbsoluteUri;

    private string Commit(string text)
    {
        File.WriteAllText(Path.Join(_source, "file.txt"), text);
        _git.Check(_source, "add", "--all");
        _git.Check(_source, "commit", "--quiet", "-m", text);
        return _git.Check(_source, "rev-parse", "HEAD");
    }

    private (int ExitCode, string[] Lines) Run(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = CommandLine.Run([.. args, "--cache", _cache], output);
        return (exitCode, output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    [Fact]
    public void Empty_cache_is_listed()
    {
        var (exitCode, lines) = Run("cache", "list");

        Assert.Equal(0, exitCode);
        Assert.Equal(new[] { "cache is empty: " + Path.GetFullPath(_cache) }, lines);
    }

    [Fact]
    public void Checkout_prints_the_working_copy_and_list_shows_two_worktrees()
    {
        var (exitCode, lines) = Run("cache", "checkout", Url, "main", Commit("one"));
        Assert.Equal(0, exitCode);
        Assert.Equal("one", File.ReadAllText(Path.Join(Assert.Single(lines), "file.txt")));
        Run("cache", "checkout", Url, "main", Commit("two"));

        var (listCode, list) = Run("cache", "list");

        Assert.Equal(0, listCode);
        Assert.Matches("^local_.+-[0-9a-f]{8}  [0-9]+\\.[0-9]  2  [0-9]{4}-[0-9]{2}-[0-9]{2}$", Assert.Single(list));
    }

    [Fact]
    public void Prune_prints_every_removed_worktree_and_the_size_freed()
    {
        var commit = Commit("one");
        Run("cache", "checkout", Url, "main", commit);
        foreach (var file in Directory.EnumerateFiles(Path.Join(_cache, "worktrees"), "*.last-used", SearchOption.AllDirectories))
        {
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-8));
        }

        var (exitCode, lines) = Run("cache", "prune", "--older-than", "7");

        Assert.Equal(0, exitCode);
        Assert.Matches($"^removed .+/{commit}$", lines[0]);
        Assert.Matches("^freed [0-9]+\\.[0-9] MB$", lines[1]);
    }

    [Fact]
    public void Invalid_number_exits_with_2()
    {
        var (exitCode, lines) = Run("cache", "prune", "--max-size", "big");

        Assert.Equal(2, exitCode);
        Assert.StartsWith("error: --older-than and --max-size expect a number", lines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Url_with_credentials_exits_with_1_and_hides_the_secret()
    {
        var (exitCode, lines) = Run("cache", "checkout", "https://user:secret@dev.example.local/org/repo", "main", new string('a', 40));

        Assert.Equal(1, exitCode);
        Assert.StartsWith("error: repository URL must not contain credentials; use the git credential helper", lines[0], StringComparison.Ordinal);
        Assert.DoesNotContain(lines, l => l.Contains("secret", StringComparison.Ordinal));
    }

    [Fact]
    public void Unknown_cache_command_prints_usage()
    {
        var (exitCode, lines) = Run("cache", "clean");

        Assert.Equal(2, exitCode);
        Assert.StartsWith("Usage:", lines[0], StringComparison.Ordinal);
    }
}
