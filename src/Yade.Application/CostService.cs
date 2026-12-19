using System.Collections.Concurrent;
using System.Globalization;
using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Stats;

namespace Yade.Application;

/// <summary>The cost overview with the time of its data and what to tell the user about it.</summary>
/// <param name="DataTime">When the rule repository was last read.</param>
/// <param name="NotCollected">Usage records of this computer not on <c>yade-stats</c> yet; counted all the same.</param>
/// <param name="Warning">"Rule repository not reachable, data of …" when the last read failed.</param>
public sealed record CostOverview(CostReport Report, DateTimeOffset DataTime, int NotCollected, string? Warning)
{
    /// <summary>"Data of 2026-12-19 14:05 · all users · 3 records of this computer not collected yet".</summary>
    public string DataText => string.Create(CultureInfo.InvariantCulture,
        $"Data of {DataTime.ToLocalTime():yyyy-MM-dd HH:mm} · all users{(NotCollected > 0 ? $" · {NotCollected} records of this computer not collected yet" : "")}");
}

/// <summary>Costs of rule execution and training for the whole team, from the rule repository (change add-direct-push,
/// designs D6 to D10): the usage records of branch <c>yade-stats</c>, the gym results under <c>evaluation/results/</c> and
/// the history of the rule files on the rule branch. Fetched when the overview opens, at most every five minutes, and on
/// Refresh; never only the data of this computer without saying so.</summary>
public sealed class CostService(YadeEnvironment environment)
{
    /// <summary>The rule repository is read again after this time; Refresh reads it at once.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(5);

    private static readonly ConcurrentDictionary<string, CostData> Cache = new(StringComparer.Ordinal);

    private readonly YadeEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    private sealed record CostData(IReadOnlyList<UsageRecord> Records, IReadOnlyList<TrainingRun> Trainings, IReadOnlyList<RuleLife> Lives, DateTimeOffset At);

    /// <summary>The overview of <paramref name="project"/> as of <paramref name="now"/>; <paramref name="refresh"/> reads
    /// the rule repository even when the last read is younger than <see cref="MaxAge"/>.</summary>
    public CostOverview Overview(Project project, bool refresh, int? plannedRules, DateTimeOffset now, string? statsFolder = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        var key = Path.GetFullPath(project.Rules);
        string? warning = null;
        CostData? cached = Cache.TryGetValue(key, out var found) ? found : null;
        CostData data;
        if (!refresh && cached is not null && now - cached.At <= MaxAge)
        {
            data = cached;
        }
        else
        {
            try
            {
                data = Read(project, now, statsFolder);
                Cache[key] = data;
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException)
            {
                if (cached is null)
                {
                    throw new InvalidOperationException("Rule repository not reachable, no data read yet: " + ex.Message, ex);
                }

                data = cached;
                warning = string.Create(CultureInfo.InvariantCulture, $"Rule repository not reachable, data of {cached.At.ToLocalTime():yyyy-MM-dd HH:mm}: {ex.Message}");
            }
        }

        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        var remote = Remote(project.Rules);
        List<UsageRecord> local = remote is null ? [] : [.. new UsageOutbox(folder).Pending(null).Where(p => p.Record.RulesRepository == remote).Select(p => p.Record)];
        var report = CostReport.Build(data.Records.Concat(local), data.Trainings, data.Lives, now, plannedRules);
        return new CostOverview(report, data.At, local.Count(l => data.Records.All(r => r.Id != l.Id)), warning);
    }

    private CostData Read(Project project, DateTimeOffset now, string? statsFolder)
    {
        var git = _environment.Git;
        var root = project.Rules;
        var remote = Remote(root) ?? throw new InvalidOperationException($"{root} has no remote 'origin'; the team's data lives in the rule repository");
        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        var records = new StatsBranch(git, folder).Read(remote);

        var branch = project.RulesBranch ?? new RuleRepository(git).CurrentBranch(root) ?? "main";
        var fetch = git.Run(root, "fetch", "--quiet", "origin", "+refs/heads/" + branch + ":refs/remotes/origin/" + branch);
        if (!fetch.Succeeded)
        {
            throw new InvalidOperationException("rule branch not fetched: " + fetch.Error.Split('\n')[0]);
        }

        var reference = "refs/remotes/origin/" + branch;
        var trainings = new List<TrainingRun>();
        var listed = git.Run(root, "ls-tree", "-r", "--name-only", reference, "--", "evaluation/results");
        string[] paths = listed.Succeeded ? listed.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];
        foreach (var path in paths)
        {
            if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // A result file never changes once written: the local copy is the same file, read without a git call.
            var local = Path.Join(root, path);
            var json = File.Exists(local) ? File.ReadAllText(local) : git.RunUntrimmed(root, "show", reference + ":" + path) is { Succeeded: true } shown ? shown.Output : null;
            if (json is not null && CostReport.ParseResult(json) is { } runs)
            {
                trainings.AddRange(runs);
            }
        }

        var lives = new List<RuleLife>();
        foreach (var rule in RuleLoader.Load(root).Rules)
        {
            var added = git.Run(root, "log", reference, "--diff-filter=A", "--format=%aI", "--", rule.RelativePath);
            var released = git.Run(root, "log", reference, "--reverse", "--format=%aI", "-G", "^status: *released", "--", rule.RelativePath);
            lives.Add(new RuleLife(rule.Id, Last(added), First(released)));
        }

        return new CostData(records, trainings, lives, now);
    }

    private string? Remote(string root) =>
        Directory.Exists(root) && _environment.Git.Run(root, "remote", "get-url", "origin") is { Succeeded: true, Output.Length: > 0 } remote ? remote.Output : null;

    private static DateTimeOffset? First(GitResult result) => Parse(result, last: false);

    private static DateTimeOffset? Last(GitResult result) => Parse(result, last: true);

    private static DateTimeOffset? Parse(GitResult result, bool last)
    {
        if (!result.Succeeded)
        {
            return null;
        }

        var lines = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0)
        {
            return null;
        }

        return DateTimeOffset.TryParse(last ? lines[^1] : lines[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }
}
