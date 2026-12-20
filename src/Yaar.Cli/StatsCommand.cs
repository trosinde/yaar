using System.Globalization;
using System.Text.Json;
using Yaar.Application;
using Yaar.Core.Stats;

namespace Yaar.Cli;

/// <summary><c>yaar stats collect|show</c>: usage statistics of the rules (change add-rule-usage-stats).</summary>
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
            var stats = new StatsService(new YaarEnvironment(environment));
            var folder = options.GetValueOrDefault("--stats");
            return positional[0] == "collect"
                ? Collect(stats.Collect(positional.Count > 1 ? positional[1] : null, folder), output)
                : Show(stats, positional[1], options.GetValueOrDefault("--since"), json, folder, output);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary>Prints what <c>stats collect</c> moved into the branch <c>yaar-stats</c> (design D3, D4). Exit code 0
    /// when nothing is left in the outbox, 1 otherwise.</summary>
    private static int Collect(StatsCollectResult result, TextWriter output)
    {
        foreach (var problem in result.Problems)
        {
            output.WriteLine("warning: " + problem);
        }

        if (result.Repositories.Count == 0)
        {
            output.WriteLine("Nothing to collect.");
            return result.Problems.Count == 0 ? 0 : 1;
        }

        foreach (var repository in result.Repositories)
        {
            if (repository.Error is { } error)
            {
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"error: {repository.Repository}: {error}; {repository.Records} records stay in the outbox ({result.Outbox})"));
                continue;
            }

            var line = string.Create(CultureInfo.InvariantCulture, $"{repository.Stored} records collected into {repository.Repository} ({StatsBranch.Branch})");
            output.WriteLine(repository.AlreadyThere > 0
                ? line + string.Create(CultureInfo.InvariantCulture, $"; {repository.AlreadyThere} of them were already there")
                : line);
        }

        return result.Failed ? 1 : 0;
    }

    /// <summary>One row per rule in review, from the branch <c>yaar-stats</c> and the records not collected yet
    /// (design D5).</summary>
    private static int Show(StatsService stats, string root, string? sinceText, bool json, string? folder, TextWriter output)
    {
        DateTimeOffset? since = null;
        if (sinceText is not null)
        {
            since = DateTimeOffset.TryParseExact(sinceText, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date)
                ? date
                : throw new ArgumentException("--since expects a date as yyyy-MM-dd");
        }

        var shown = stats.Show(root, since, folder);
        var report = shown.Report;
        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(report.Rules, Json));
            return 0;
        }

        foreach (var problem in shown.Problems)
        {
            output.WriteLine("warning: " + problem);
        }

        var title = string.Create(CultureInfo.InvariantCulture, $"Usage of {report.Rules.Count} rules in review over {report.ReviewCount} reviews");
        if (since is { } from)
        {
            title += string.Create(CultureInfo.InvariantCulture, $" since {from:yyyy-MM-dd}");
        }

        if (shown.NotCollected > 0)
        {
            title += string.Create(CultureInfo.InvariantCulture, $" ({shown.NotCollected} not collected yet)");
        }

        output.WriteLine(title + string.Create(CultureInfo.InvariantCulture, $" · marks from {shown.MinReviews} reviews on"));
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
        string[] header = ["Rule", "Reviews", "Applicable", "No finding", "Finding", "Findings", "Errors", "Tokens", "Cost USD", "Training USD", "Last applied", "Mark"];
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
            r.TrainingUsd.ToString("0.000", CultureInfo.InvariantCulture),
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
}
