using System.Globalization;
using System.Text.Json;
using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Stats;

namespace Yade.Cli;

/// <summary><c>yade stats collect|show</c>: usage statistics of the rules (change add-rule-usage-stats).</summary>
internal static class StatsCommand
{
    private static readonly string[] Options = ["--stats", "--since"];

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>Runs a stats command; returns the exit code, or null for an unknown command.</summary>
    public static int? Run(string[] args, TextWriter output, Func<string, string?> environment)
    {
        var positional = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        var json = false;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--json")
            {
                json = true;
            }
            else if (!args[i].StartsWith("--", StringComparison.Ordinal))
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

        if (positional is not (["collect"] or ["collect", _] or ["show", _]))
        {
            return null;
        }

        try
        {
            var git = new GitRunner();
            var folder = UsageOutbox.ResolveFolder(options.GetValueOrDefault("--stats"), environment);
            return positional[0] == "collect"
                ? Collect(positional.Count > 1 ? positional[1] : null, git, folder, output)
                : Show(positional[1], options.GetValueOrDefault("--since"), json, git, folder, output);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary>Moves the outbox into the branch <c>yade-stats</c> of each rule repository (design D3, D4). Exit code
    /// 0 when nothing is left in the outbox, 1 otherwise.</summary>
    private static int Collect(string? root, GitRunner git, string folder, TextWriter output)
    {
        var outbox = new UsageOutbox(folder);
        var problems = new List<string>();
        var pending = outbox.Pending(problems);
        foreach (var problem in problems)
        {
            output.WriteLine("warning: " + problem);
        }

        if (root is not null)
        {
            var url = RemoteOf(root, git);
            pending = pending.Where(p => p.Record.RulesRepository == url).ToList();
        }

        if (pending.Count == 0)
        {
            output.WriteLine("Nothing to collect.");
            return problems.Count == 0 ? 0 : 1;
        }

        var failed = problems.Count > 0;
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

                var already = result.Stored.Count - result.Added;
                var line = string.Create(CultureInfo.InvariantCulture, $"{result.Stored.Count} records collected into {group.Key} ({StatsBranch.Branch})");
                output.WriteLine(already > 0
                    ? line + string.Create(CultureInfo.InvariantCulture, $"; {already} of them were already there")
                    : line);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
            {
                failed = true;
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"error: {group.Key}: {ex.Message}; {records.Count} records stay in the outbox ({folder})"));
            }
        }

        return failed ? 1 : 0;
    }

    /// <summary>One row per rule in review, from the branch <c>yade-stats</c> and the records not collected yet
    /// (design D5).</summary>
    private static int Show(string root, string? sinceText, bool json, GitRunner git, string folder, TextWriter output)
    {
        DateTimeOffset? since = null;
        if (sinceText is not null)
        {
            since = DateTimeOffset.TryParseExact(sinceText, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date)
                ? date
                : throw new ArgumentException("--since expects a date as yyyy-MM-dd");
        }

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

        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(report.Rules, Json));
            return 0;
        }

        foreach (var problem in problems)
        {
            output.WriteLine("warning: " + problem);
        }

        var title = string.Create(CultureInfo.InvariantCulture, $"Usage of {report.Rules.Count} rules in review over {report.ReviewCount} reviews");
        if (since is { } from)
        {
            title += string.Create(CultureInfo.InvariantCulture, $" since {from:yyyy-MM-dd}");
        }

        if (local.Count > 0)
        {
            title += string.Create(CultureInfo.InvariantCulture, $" ({local.Count} not collected yet)");
        }

        output.WriteLine(title + string.Create(CultureInfo.InvariantCulture, $" · marks from {minReviews} reviews on"));
        output.WriteLine();
        Table(report.Rules, output);
        if (report.OtherRuleEntries > 0)
        {
            output.WriteLine();
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Rules no longer in review: {report.OtherRuleEntries} entries, {report.OtherRuleTokens} tokens."));
        }

        return 0;
    }

    private static void Table(IReadOnlyList<RuleUsage> rows, TextWriter output)
    {
        string[] header = ["Rule", "Reviews", "Applicable", "No finding", "Finding", "Findings", "Errors", "Tokens", "Cost USD", "Last applied", "Mark"];
        var cells = rows.Select(r => new[]
        {
            r.RuleId,
            Number(r.Reviews),
            Number(r.Applicable),
            Number(r.CheckedWithoutFinding),
            Number(r.WithFinding),
            Number(r.Findings),
            Number(r.Errors),
            (r.InputTokens + r.OutputTokens).ToString("N0", CultureInfo.InvariantCulture),
            r.CostUsd is { } cost ? cost.ToString("0.000", CultureInfo.InvariantCulture) + (r.CostComplete ? "" : "+") : "unknown",
            r.LastApplied is { } last ? last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "never",
            r.Mark ?? "",
        }).ToList();
        var widths = header.Select((h, i) => cells.Select(c => c[i].Length).Append(h.Length).Max()).ToArray();
        output.WriteLine(Line(header, widths).TrimEnd());
        output.WriteLine(string.Join("  ", widths.Select(w => new string('-', w))));
        foreach (var row in cells)
        {
            output.WriteLine(Line(row, widths).TrimEnd());
        }

        static string Line(string[] values, int[] widths) =>
            string.Join("  ", values.Select((v, i) => i is 0 or 9 or 10 ? v.PadRight(widths[i]) : v.PadLeft(widths[i])));

        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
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
