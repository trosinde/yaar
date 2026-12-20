using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Gym;
using Yade.Core.Stats;

namespace Yade.Application;

/// <summary>One rule repository of <c>stats collect</c>: how many records went in, or why none did.</summary>
/// <param name="Records">Records of the outbox for this repository.</param>
/// <param name="AlreadyThere">Stored records the branch had before.</param>
/// <param name="Error">Why collecting failed; the records stay in the outbox.</param>
public sealed record StatsCollected(string Repository, int Records, int Stored, int AlreadyThere, string? Error);

/// <summary>Result of <c>stats collect</c>. No groups means nothing was pending.</summary>
public sealed record StatsCollectResult(IReadOnlyList<string> Problems, IReadOnlyList<StatsCollected> Repositories, string Outbox)
{
    /// <summary>True when something stays in the outbox or could not be read.</summary>
    public bool Failed => Problems.Count > 0 || Repositories.Any(r => r.Error is not null);
}

/// <summary>Usage of the rules in review: the report, problems while reading, and records not collected yet.</summary>
public sealed record StatsReport(UsageReport Report, IReadOnlyList<string> Problems, int NotCollected, int MinReviews);

/// <summary>Usage statistics of the rules (change add-rule-usage-stats).</summary>
public sealed class StatsService(YadeEnvironment environment)
{
    private readonly YadeEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>Moves the outbox into the branch <c>yade-stats</c> of each rule repository (design D3, D4); with
    /// <paramref name="root"/> only the records of that rule repository.</summary>
    public StatsCollectResult Collect(string? root, string? statsFolder)
    {
        var git = _environment.Git;
        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        var outbox = new UsageOutbox(folder);
        var problems = new List<string>();
        // Records of a rule folder without remote stay on this computer: there is no repository to collect them into.
        var pending = outbox.Pending(problems).Where(p => !p.Record.RulesRepository.StartsWith(UsageRecord.LocalPrefix, StringComparison.Ordinal)).ToList();
        if (root is not null)
        {
            var url = RemoteOf(root, git);
            pending = pending.Where(p => p.Record.RulesRepository == url).ToList();
        }

        var collected = new List<StatsCollected>();
        var branch = new StatsBranch(git, folder);
        foreach (var group in pending.GroupBy(p => p.Record.RulesRepository, StringComparer.Ordinal))
        {
            var records = group.ToList();
            try
            {
                var result = branch.Collect(group.Key, records.Select(r => r.Record).ToList());
                var stored = result.Stored.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
                foreach (var (file, _) in records.Where(r => stored.Contains(r.Record.Id)))
                {
                    UsageOutbox.Remove(file);
                }

                collected.Add(new StatsCollected(group.Key, records.Count, result.Stored.Count, result.Stored.Count - result.Added, null));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
            {
                collected.Add(new StatsCollected(group.Key, records.Count, 0, 0, ex.Message));
            }
        }

        return new StatsCollectResult(problems, collected, folder);
    }

    /// <summary>Usage records of reviews on this computer for the rule repository of <paramref name="root"/> that are not
    /// collected into the branch <c>yade-stats</c> yet (change polish-reporting).</summary>
    public int Pending(string root, string? statsFolder)
    {
        if (!Directory.Exists(root) || _environment.Git.Run(root, "remote", "get-url", "origin") is not { Succeeded: true, Output.Length: > 0 } remote)
        {
            return 0;
        }

        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        return new UsageOutbox(folder).Pending(null).Count(p => p.Record.RulesRepository == remote.Output);
    }

    /// <summary>One row per rule in review, from the branch <c>yade-stats</c> and the records not collected yet
    /// (design D5).</summary>
    public StatsReport Show(string root, DateTimeOffset? since, string? statsFolder)
    {
        var git = _environment.Git;
        var folder = UsageOutbox.ResolveFolder(statsFolder, _environment.Variables);
        var loaded = RuleLoader.Load(root);
        var inReview = loaded.Rules
            .Where(r => r.Enabled && r.Status is RuleStatus.Observe or RuleStatus.Released)
            .Select(r => r.Id)
            .ToList();
        var url = RemoteOf(root, git);
        var problems = new List<string>();
        var records = new StatsBranch(git, folder).Read(url, problems).ToList();
        var local = new UsageOutbox(folder).Pending(problems).Where(p => p.Record.RulesRepository == url).Select(p => p.Record).ToList();
        records.AddRange(local);
        var minReviews = loaded.Config.Stats.MinReviews;
        var report = UsageStats.Aggregate(records, inReview, since, minReviews);
        // Training cost per rule from the gym results of the rule folder (change add-direct-push).
        var training = inReview.ToDictionary(id => id, id => GymReport.ResultFiles(root, id)
            .Select(f => CostReport.ParseResult(File.ReadAllText(Path.Join(root, f))) ?? [])
            .SelectMany(runs => runs)
            .Where(r => since is null || r.Started >= since)
            .Sum(r => r.CostUsd), StringComparer.Ordinal);
        report = report with { Rules = [.. report.Rules.Select(r => r with { TrainingUsd = training.GetValueOrDefault(r.RuleId) })] };
        return new StatsReport(report, problems, local.Count, minReviews);
    }

    private static string RemoteOf(string root, GitRunner git)
    {
        if (!Directory.Exists(root))
        {
            throw new ArgumentException($"rule folder not found: {root}");
        }

        var remote = git.Run(root, "remote", "get-url", "origin");
        return remote.Succeeded && remote.Output.Length > 0
            ? remote.Output
            : throw new InvalidOperationException($"{root} has no remote 'origin'; usage statistics live in the rule repository's branch {StatsBranch.Branch}");
    }
}
