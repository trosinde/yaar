using System.Collections.Concurrent;
using System.Globalization;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Core.Stats;

namespace Yaar.Application;

/// <summary>The cost overview with the time of its data and what to tell the user about it.</summary>
/// <param name="DataTime">When the rule repository was last read.</param>
/// <param name="NotCollected">Usage records of this computer not on <c>yaar-stats</c> yet; counted all the same.</param>
/// <param name="Warning">"Rule repository not reachable, data of …" when the last read failed.</param>
public sealed record CostOverview(CostReport Report, DateTimeOffset DataTime, int NotCollected, string? Warning)
{
    /// <summary>"Data of 2026-12-19 14:05 · all users · 3 records of this computer not collected yet".</summary>
    public string DataText => string.Create(CultureInfo.InvariantCulture,
        $"Data of {DataTime.ToLocalTime():yyyy-MM-dd HH:mm} · all users{(NotCollected > 0 ? $" · {NotCollected} records of this computer not collected yet" : "")}");
}

/// <summary>What reading the costs does now and the part done (0 to 1), for the job list.</summary>
public sealed record CostStep(string Text, double Fraction);

/// <summary>Costs of rule execution and training for the whole team, from the rule repository (change add-direct-push,
/// designs D6 to D10): the usage records of branch <c>yaar-stats</c>, the gym results under <c>evaluation/results/</c> and
/// the history of the rule files on the rule branch. Fetched when the overview opens, at most every five minutes, and on
/// Refresh; never only the data of this computer without saying so.</summary>
public sealed class CostService(YaarEnvironment environment)
{
    /// <summary>The rule repository is read again after this time; Refresh reads it at once.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(5);

    private static readonly ConcurrentDictionary<string, CostData> Cache = new(StringComparer.Ordinal);

    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    private sealed record CostData(IReadOnlyList<UsageRecord> Records, IReadOnlyList<TrainingRun> Trainings, IReadOnlyList<RuleLife> Lives,
        IReadOnlyDictionary<string, string> Statuses, DateTimeOffset At);

    /// <summary>The overview of <paramref name="project"/> as of <paramref name="now"/>; <paramref name="refresh"/> reads
    /// the rule repository even when the last read is younger than <see cref="MaxAge"/>. <paramref name="cancel"/> is
    /// looked at between the git commands.</summary>
    public CostOverview Overview(Project project, bool refresh, int? plannedRules, DateTimeOffset now, string? statsFolder = null,
        IProgress<CostStep>? steps = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        var key = Path.GetFullPath(project.Rules);
        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        var remote = Remote(project.Rules);
        var prices = Prices();
        if (remote is null)
        {
            // No rule repository to share: the costs of this computer only, from its outbox (change fix-costs-count-every-call).
            var own = UsageRecord.LocalPrefix + key;
            List<UsageRecord> mine = [.. new UsageOutbox(folder).Pending(null).Where(p => p.Record.RulesRepository == own).Select(p => p.Record)];
            var statuses = Statuses(project.Rules);
            var alone = CostReport.Build(mine, [], [], now, plannedRules, prices, id => statuses.GetValueOrDefault(id));
            return new CostOverview(alone, now, 0, "The rule folder has no remote 'origin': costs of this computer only.");
        }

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
                data = Read(project, now, statsFolder, steps, cancel);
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

        List<UsageRecord> local = [.. new UsageOutbox(folder).Pending(null).Where(p => p.Record.RulesRepository == remote).Select(p => p.Record)];
        var report = CostReport.Build(data.Records.Concat(local), data.Trainings, data.Lives, now, plannedRules, prices,
            id => data.Statuses.GetValueOrDefault(id));
        return new CostOverview(report, data.At, local.Count(l => data.Records.All(r => r.Id != l.Id)), warning);
    }

    /// <summary>The usage records of the team and of this computer that the cost overview counts (change
    /// add-performance-reporting); read like <see cref="Overview"/>, from the same cache.</summary>
    public IReadOnlyList<UsageRecord> Records(Project project, bool refresh, DateTimeOffset now, string? statsFolder = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        var key = Path.GetFullPath(project.Rules);
        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        var remote = Remote(project.Rules);
        if (remote is null)
        {
            var own = UsageRecord.LocalPrefix + key;
            return [.. new UsageOutbox(folder).Pending(null).Where(p => p.Record.RulesRepository == own).Select(p => p.Record)];
        }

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
                data = Read(project, now, statsFolder, null, cancel);
                Cache[key] = data;
            }
            catch (Exception ex) when ((ex is InvalidOperationException or IOException or ArgumentException) && cached is not null)
            {
                data = cached;
            }
        }

        var local = new UsageOutbox(folder).Pending(null).Where(p => p.Record.RulesRepository == remote).Select(p => p.Record);
        return [.. data.Records, .. local.Where(l => data.Records.All(r => r.Id != l.Id))];
    }

    /// <summary>True when <see cref="Overview"/> without refresh needs no read of the rule repository.</summary>
    public static bool IsFresh(Project project, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(project);
        return Cache.TryGetValue(Path.GetFullPath(project.Rules), out var found) && now - found.At <= MaxAge;
    }

    private CostData Read(Project project, DateTimeOffset now, string? statsFolder, IProgress<CostStep>? steps, CancellationToken cancel)
    {
        var prices = Prices();
        void Step(string text, double fraction)
        {
            cancel.ThrowIfCancellationRequested();
            steps?.Report(new CostStep(text, fraction));
        }

        var git = _environment.Git;
        var root = project.Rules;
        var remote = Remote(root) ?? throw new InvalidOperationException($"{root} has no remote 'origin'; the team's data lives in the rule repository");
        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        Step("fetching the usage records …", 0.05);
        var records = new StatsBranch(git, folder).Read(remote);

        var branch = project.RulesBranch ?? new RuleRepository(git).CurrentBranch(root) ?? "main";
        Step("fetching the rule branch " + branch + " …", 0.35);
        var fetch = git.Run(root, "fetch", "--quiet", "origin", "+refs/heads/" + branch + ":refs/remotes/origin/" + branch);
        if (!fetch.Succeeded)
        {
            throw new InvalidOperationException("rule branch not fetched: " + fetch.Error.Split('\n')[0]);
        }

        var reference = "refs/remotes/origin/" + branch;
        var trainings = new List<TrainingRun>();
        var listed = git.Run(root, "ls-tree", "-r", "--name-only", reference, "--", "evaluation/results");
        string[] paths = listed.Succeeded
            ? [.. listed.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(p => p.EndsWith(".json", StringComparison.OrdinalIgnoreCase))]
            : [];
        foreach (var (path, index) in paths.Select((p, i) => (p, i)))
        {
            Step(string.Create(CultureInfo.InvariantCulture, $"reading gym result {index + 1} of {paths.Length} …"), 0.5 + (0.3 * index / paths.Length));

            // A result file never changes once written: the local copy is the same file, read without a git call.
            var local = Path.Join(root, path);
            var json = File.Exists(local) ? File.ReadAllText(local) : git.RunUntrimmed(root, "show", reference + ":" + path) is { Succeeded: true } shown ? shown.Output : null;
            if (json is not null && CostReport.ParseResult(json, prices) is { } runs)
            {
                trainings.AddRange(runs);
            }
        }

        Step("reading the history of the rules …", 0.8);
        var history = RuleHistory.Read(git, root, reference);
        var loaded = RuleLoader.Load(root).Rules;
        List<RuleLife> lives = [.. loaded.Select(r => history.TryGetValue(r.RelativePath, out var life)
            ? new RuleLife(r.Id, life.Created, life.Released)
            : new RuleLife(r.Id, null, null))];
        return new CostData(records, trainings, lives, Statuses(root), now);
    }

    /// <summary>Current status of each rule, for usage entries written before the status was kept.</summary>
    private static Dictionary<string, string> Statuses(string root) => Directory.Exists(root)
        ? RuleLoader.Load(root).Rules.DistinctBy(r => r.Id, StringComparer.Ordinal)
            .ToDictionary(r => r.Id, r => r.Status.ToString().ToLowerInvariant(), StringComparer.Ordinal)
        : new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Today's price list of <c>models.json</c>: calls that ran before their model had a price are priced from
    /// their tokens (change fix-costs-count-every-call). Without readable settings nothing is priced later.</summary>
    private Func<string, ModelPrice?> Prices()
    {
        try
        {
            var prices = _environment.LoadModelSettings(null).Prices;
            return model => prices.TryGetValue(model, out var price) ? price : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
        {
            return _ => null;
        }
    }

    private string? Remote(string root) =>
        Directory.Exists(root) && _environment.Git.Run(root, "remote", "get-url", "origin") is { Succeeded: true, Output.Length: > 0 } remote ? remote.Output : null;
}

/// <summary>The costs of one project of YAAR Web for the server admins (change add-web-costs).</summary>
/// <param name="SharedWith">Other projects with the same rule repository: their costs are the same and count once in the sum.</param>
public sealed record ProjectCostRow(string Project, string RulesRepository, decimal MonthUsd, decimal YearUsd, decimal? ExpectedYearUsd,
    int CallsWithoutPrice, IReadOnlyList<string> SharedWith);

/// <summary>The costs of all projects and their sum, every rule repository counted once (change add-web-costs, design D2).</summary>
public sealed record CostSum(IReadOnlyList<ProjectCostRow> Rows, decimal MonthUsd, decimal YearUsd, decimal? ExpectedYearUsd, int CallsWithoutPrice)
{
    /// <summary>Rows and sum of several projects; projects of the same rule repository share one cost.</summary>
    public static CostSum Of(IEnumerable<(string Project, string RulesRepository, CostReport Report)> projects)
    {
        ArgumentNullException.ThrowIfNull(projects);
        var list = projects.ToList();
        static string Key(string repository) => repository.Trim().TrimEnd('/').ToUpperInvariant();
        var rows = list.Select(p =>
        {
            var year = p.Report.Years.FirstOrDefault(y => y.Running);
            var month = year?.Months.FirstOrDefault(m => m.Running);
            var shared = list.Where(o => o.Project != p.Project && Key(o.RulesRepository) == Key(p.RulesRepository)).Select(o => o.Project)
                .Order(StringComparer.Ordinal).ToList();
            return new ProjectCostRow(p.Project, p.RulesRepository, month?.Cost.TotalUsd ?? 0m, year?.Actual.TotalUsd ?? 0m,
                year?.Expected?.TotalUsd, year?.Actual.CallsWithoutPrice ?? 0, shared);
        }).OrderBy(r => r.Project, StringComparer.Ordinal).ToList();
        var once = rows.GroupBy(r => Key(r.RulesRepository)).Select(g => g.First()).ToList();
        decimal? expected = once.Count == 0 || once.Any(r => r.ExpectedYearUsd is null) ? null : once.Sum(r => r.ExpectedYearUsd!.Value);
        return new CostSum(rows, once.Sum(r => r.MonthUsd), once.Sum(r => r.YearUsd), expected, once.Sum(r => r.CallsWithoutPrice));
    }
}
