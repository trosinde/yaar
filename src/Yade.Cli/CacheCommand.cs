using System.Globalization;
using Yade.Core.Cache;

namespace Yade.Cli;

/// <summary><c>yade cache checkout|list|prune</c> (spec <c>repo-cache</c>).</summary>
internal static class CacheCommand
{
    private static readonly string[] Options = ["--cache", "--older-than", "--max-size"];

    /// <summary>Runs a cache command; returns the exit code, or null for an unknown command.</summary>
    public static int? Run(string[] args, TextWriter output, Func<string, string?> environment)
    {
        var positional = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(args[i]);
            }
            else if (Array.IndexOf(Options, args[i]) >= 0 && i + 1 < args.Length)
            {
                options[args[i]] = args[++i];
            }
            else
            {
                return null;
            }
        }

        var layout = new CacheLayout(CacheLayout.ResolveRoot(options.GetValueOrDefault("--cache"), environment));
        var git = new GitRunner();
        try
        {
            return positional switch
            {
                ["checkout", var url, var gitRef, var commit] => Checkout(new RepoCache(layout, git), url, gitRef, commit, output),
                ["list"] => ListRepos(layout, new CacheMaintenance(layout, git), output),
                ["prune"] => PruneCache(new CacheMaintenance(layout, git), options, output),
                _ => null,
            };
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int Checkout(RepoCache cache, string url, string gitRef, string commit, TextWriter output)
    {
        using var lease = cache.Checkout(url, gitRef, commit);
        output.WriteLine(lease.WorkingCopy);
        return 0;
    }

    private static int ListRepos(CacheLayout layout, CacheMaintenance maintenance, TextWriter output)
    {
        var repos = maintenance.List();
        if (repos.Count == 0)
        {
            output.WriteLine("cache is empty: " + layout.Root);
            return 0;
        }

        foreach (var repo in repos)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{repo.Key}  {Megabytes(repo.Bytes)}  {repo.Worktrees}  {repo.LastUsedUtc:yyyy-MM-dd}"));
        }

        return 0;
    }

    private static int PruneCache(CacheMaintenance maintenance, Dictionary<string, string> options, TextWriter output)
    {
        var days = 7.0;
        var gigabytes = 10.0;
        if ((options.TryGetValue("--older-than", out var d) && !TryParse(d, out days))
            || (options.TryGetValue("--max-size", out var g) && !TryParse(g, out gigabytes)))
        {
            output.WriteLine("error: --older-than and --max-size expect a number, e.g. --older-than 7 --max-size 10");
            return 2;
        }

        var result = maintenance.Prune(TimeSpan.FromDays(days), (long)(gigabytes * 1024 * 1024 * 1024));
        foreach (var removed in result.Removed)
        {
            output.WriteLine("removed " + removed);
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"freed {Megabytes(result.FreedBytes)} MB"));
        return 0;
    }

    private static bool TryParse(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0;

    private static string Megabytes(long bytes) =>
        (bytes / 1024.0 / 1024.0).ToString("0.0", CultureInfo.InvariantCulture);
}
