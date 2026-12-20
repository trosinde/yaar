using System.Globalization;
using Yaar.Application;

namespace Yaar.Cli;

/// <summary><c>yaar cache checkout|list|prune</c> (spec <c>repo-cache</c>).</summary>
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

        var cache = new CacheService(new YaarEnvironment(environment));
        var folder = options.GetValueOrDefault("--cache");
        try
        {
            return positional switch
            {
                ["checkout", var url, var gitRef, var commit] => Checkout(cache.Checkout(folder, url, gitRef, commit), output),
                ["list"] => ListRepos(cache.List(folder), output),
                ["prune"] => PruneCache(cache, folder, options, output),
                _ => null,
            };
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int Checkout(string workingCopy, TextWriter output)
    {
        output.WriteLine(workingCopy);
        return 0;
    }

    private static int ListRepos(CacheListing listing, TextWriter output)
    {
        if (listing.Repositories.Count == 0)
        {
            output.WriteLine("cache is empty: " + listing.Root);
            return 0;
        }

        foreach (var repo in listing.Repositories)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{repo.Key}  {Megabytes(repo.Bytes)}  {repo.Worktrees}  {repo.LastUsedUtc:yyyy-MM-dd}"));
        }

        return 0;
    }

    private static int PruneCache(CacheService cache, string? folder, Dictionary<string, string> options, TextWriter output)
    {
        var days = 7.0;
        var gigabytes = 10.0;
        if ((options.TryGetValue("--older-than", out var d) && !TryParse(d, out days))
            || (options.TryGetValue("--max-size", out var g) && !TryParse(g, out gigabytes)))
        {
            output.WriteLine("error: --older-than and --max-size expect a number, e.g. --older-than 7 --max-size 10");
            return 2;
        }

        var result = cache.Prune(folder, TimeSpan.FromDays(days), (long)(gigabytes * 1024 * 1024 * 1024));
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
