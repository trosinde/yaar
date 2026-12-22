using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Models;

namespace Yaar.Cli;

/// <summary><c>yaar gym measure</c> (spec <c>gym-measure</c>).</summary>
internal static class GymCommand
{
    private static readonly string[] Options =
        ["--models", "--runs", "--parallel", "--models-file", "--cache", "--status", "--model", "--level", "--reason", "--severity",
         "--name", "--expect", "--file", "--from", "--line", "--runs-dir", "--max-measurements"];

    private static readonly string[] Flags = ["--no-commit", "--no-push", "--list", "--all"];

    /// <summary>Runs a gym command; returns the exit code, or null for an unknown command.</summary>
    public static int? Run(
        string[] args,
        TextWriter output,
        Func<string, string?> environment,
        HttpMessageHandler? handler = null,
        IKeyStore? store = null)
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
            else if (Array.IndexOf(Flags, args[i]) >= 0)
            {
                options[args[i]] = "true";
            }
            else
            {
                return null;
            }
        }

        var yaar = new YaarEnvironment(environment, store, handler);
        var gym = new GymService(yaar);
        var publish = new PublishService(yaar);
        try
        {
            switch (positional)
            {
                case ["classify", var classifyRoot, var classifyRule]:
                    return Classify(gym, classifyRoot, classifyRule, options, output);
                case ["release", var releaseRoot, var releaseRule]:
                    return Release(gym, publish, releaseRoot, releaseRule, options, output);
                case ["add-case", var caseRoot, var caseRule]:
                    return AddCaseCommand(caseRoot, caseRule, options, output);
                case ["show", var showRoot, var showRule]:
                    return Show(gym, showRoot, showRule, options, output);
                case ["status"]:
                    return Status(gym, null, options, output);
                case ["status", var statusRoot]:
                    return Status(gym, statusRoot, options, output);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException
            or HttpRequestException or TaskCanceledException or PlatformNotSupportedException or System.ComponentModel.Win32Exception)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }

        if (positional is not ["measure", var root, var ruleId])
        {
            return null;
        }

        if (!TryNumber(options, "--runs", GymMeasure.DefaultRuns, out var runs)
            || !TryNumber(options, "--parallel", GymMeasure.DefaultParallel, out var parallel)
            || !TryNumber(options, "--max-measurements", GymRuns.DefaultMaxActive, out _))
        {
            output.WriteLine("error: --runs, --parallel and --max-measurements expect a whole number of at least 1");
            return 2;
        }

        try
        {
            return Measure(gym, publish, root, ruleId, options, runs, parallel, output);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException
            or HttpRequestException or TaskCanceledException or PlatformNotSupportedException or System.ComponentModel.Win32Exception)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int Measure(
        GymService gym,
        PublishService publish,
        string root,
        string ruleId,
        Dictionary<string, string> options,
        int runs,
        int parallel,
        TextWriter output)
    {
        TryNumber(options, "--max-measurements", GymRuns.DefaultMaxActive, out var maxActive);
        var all = options.ContainsKey("--all");
        var requested = options.TryGetValue("--models", out var list)
            ? list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : null;
        var prepared = gym.Prepare(new GymMeasureRequest(root, ruleId, requested, runs, parallel, maxActive, all,
            options.GetValueOrDefault("--models-file"), options.GetValueOrDefault("--cache"), options.GetValueOrDefault("--runs-dir")));
        foreach (var problem in prepared.Problems)
        {
            output.WriteLine(problem);
        }

        if (prepared.Error is not null)
        {
            output.WriteLine("error: " + prepared.Error);
        }

        if (prepared.Measurement is not { } measurement)
        {
            return 1;
        }

        using (measurement)
        {
            var total = measurement.Total;
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Measuring {measurement.Rule.Id}: {measurement.Models.Count} models × {measurement.Cases.Count} cases × {runs} runs = {(all ? "" : "up to ")}{total} calls, up to {parallel} at once"));
            if (!all)
            {
                output.WriteLine("Cheapest model first; the next only if it fails, a model stops once it cannot pass (--all measures everything).");
            }

            var result = gym.Run(measurement, new Reporter<GymEvent>(e =>
            {
                switch (e)
                {
                    case GymRunFinished finished:
                        var run = finished.Run;
                        var left = finished.Left is { } time ? " · " + Left(time) : "";
                        var outcome = run.Unavailable ? "not run (" + run.Error + ")" : run.Error is null ? (run.Hit ? "hit" : "miss") : "miss (" + run.Error + ")";
                        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                            $"[{finished.Done.ToString(CultureInfo.InvariantCulture).PadLeft(finished.Total.ToString(CultureInfo.InvariantCulture).Length)}/{finished.Total}] {run.Model} · {run.Case} · run {run.Run}/{run.Runs} · {outcome} · {run.Duration.TotalSeconds:0.0} s{left}"));
                        break;
                    case GymCasePreparing preparing:
                        output.WriteLine($"Pull request case '{preparing.Case.Name}': reading the changed files from the cache ...");
                        break;
                    case GymCacheMessage message:
                        output.WriteLine("  " + message.Message);
                        break;
                }

                output.Flush();
            }));

            output.WriteLine();
            foreach (var line in GymReport.Render(result))
            {
                output.WriteLine(line);
            }

            output.WriteLine("Result: " + GymService.SaveResult(measurement, result));
            if (!options.ContainsKey("--no-push") && publish.HasRemote(root))
            {
                output.WriteLine(publish.Publish(CliProject(root), PublishService.ResultFiles(root, [ruleId]), "yaar gym: " + ruleId,
                    $"Gym result of {ruleId}, proposal {result.Proposal?.Model.Id ?? "none"}. Opened by YAAR; completes by itself.").Text);
            }

            return result.Proposal is null ? 1 : 0;
        }
    }

    /// <summary>The rule folder as a project: the rule branch is its current branch, the pull request goes to its
    /// <c>origin</c>.</summary>
    private static Project CliProject(string root) => new(Path.GetFileName(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)), "", root);

    private static string Left(TimeSpan left) => left.TotalSeconds < 60
        ? string.Create(CultureInfo.InvariantCulture, $"about {Math.Max(1, (int)Math.Round(left.TotalSeconds))} s left")
        : string.Create(CultureInfo.InvariantCulture, $"about {(int)Math.Ceiling(left.TotalMinutes)} min left");

    /// <summary><c>yaar gym show &lt;root&gt; &lt;rule-id&gt; [--list]</c>: the last measurement as one table (boxes per case,
    /// percent, gate 1, cost, time) from its result file; <c>--list</c> lists every measurement of the rule.</summary>
    private static int Show(GymService gym, string root, string ruleId, Dictionary<string, string> options, TextWriter output)
    {
        var shown = gym.Show(root, ruleId, options.ContainsKey("--list"), options.GetValueOrDefault("--models-file"));
        var files = shown.Files;
        if (files.Count == 0)
        {
            output.WriteLine($"No measurement of {ruleId} yet; run yaar gym measure first.");
            return 1;
        }

        if (shown.Table is not { } table)
        {
            for (var i = 0; i < shown.History.Count; i++)
            {
                var stored = shown.History[i];
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{i + 1,2}  {stored.Started.ToLocalTime():yyyy-MM-dd HH:mm}  proposal {stored.Proposal ?? "none"}  {string.Join("  ", stored.Models.Select(m => $"{m.Id} {Percent(m)} %"))}"));
            }

            return 0;
        }

        foreach (var line in table.Above)
        {
            output.WriteLine(line);
        }

        TextTable.Write(output, table.Columns, table.Rows, aligned: !Console.IsOutputRedirected);
        foreach (var line in table.Below)
        {
            output.WriteLine(line);
        }

        if (files.Count > 1)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{files.Count - 1} older measurements: yaar gym show {ruleId} --list"));
        }

        return 0;
    }

    private static int Percent(StoredModel model)
    {
        var runs = model.Cases.Sum(c => c.Runs);
        var right = model.Cases.Sum(c => c.Hits);
        return runs == 0 ? 0 : (int)Math.Round(100.0 * right / runs, MidpointRounding.AwayFromZero);
    }

    /// <summary><c>yaar gym status [root]</c>: running measurements and those of the last day, one row each.</summary>
    private static int Status(GymService gym, string? root, Dictionary<string, string> options, TextWriter output)
    {
        var runs = gym.Status(root, options.GetValueOrDefault("--runs-dir"));
        if (runs.Count == 0)
        {
            output.WriteLine("No measurement running or finished in the last day.");
            return 0;
        }

        string[] header = ["Rule", "Progress", "Started", "Left", "State", "Proposal", "Rule folder"];
        var rows = runs.Select(r => new[]
        {
            r.Rule,
            string.Create(CultureInfo.InvariantCulture, $"{r.Done}/{r.Total} ({(r.Total == 0 ? 0 : 100 * r.Done / r.Total)}%)"),
            r.Started.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            r.IsActive && r.Remaining is { } left ? Left(left) : "-",
            r.Shown,
            r.Proposal ?? "-",
            r.Root,
        }).ToList();
        output.WriteLine("| " + string.Join(" | ", header) + " |");
        output.WriteLine("|" + string.Concat(header.Select(_ => "---|")));
        foreach (var row in rows)
        {
            output.WriteLine("| " + string.Join(" | ", row) + " |");
        }

        var running = runs.Count(r => r.IsActive);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{running} running, at most {GymRuns.DefaultMaxActive} at once."));
        return 0;
    }

    private static int Classify(GymService gym, string root, string ruleId, Dictionary<string, string> options, TextWriter output)
    {
        var (rule, proposal) = gym.Classify(root, ruleId, options.GetValueOrDefault("--model"), options.GetValueOrDefault("--models-file"));
        output.WriteLine($"{rule.Id} {rule.Title}");
        output.WriteLine($"Proposal: {proposal.Level} {GymClassify.Name(proposal.Severity)} (now: {rule.Level} {GymClassify.Name(rule.Severity)})");
        output.WriteLine("Reason: " + proposal.Reason);
        output.WriteLine("Similar: " + (proposal.Similar.Count == 0
            ? "none"
            : string.Join(", ", proposal.Similar.Select(r => $"{r.Id} ({r.Level} {GymClassify.Name(r.Severity)})"))));
        return 0;
    }

    private static int Release(GymService gym, PublishService publish, string root, string ruleId, Dictionary<string, string> options, TextWriter output)
    {
        var status = options.GetValueOrDefault("--status", "observe") switch
        {
            "observe" => RuleStatus.Observe,
            "released" => RuleStatus.Released,
            "draft" => RuleStatus.Draft,
            var other => throw new ArgumentException($"--status: unknown value '{other}' (expected draft, observe, released)"),
        };
        Severity? severity = options.GetValueOrDefault("--severity") switch
        {
            null => null,
            "critical" => Severity.Critical,
            "major" => Severity.Major,
            "minor" => Severity.Minor,
            var other => throw new ArgumentException($"--severity: unknown value '{other}' (expected critical, major, minor)"),
        };

        var commit = !options.ContainsKey("--no-commit");
        if (commit && !options.ContainsKey("--no-push") && publish.HasRemote(root))
        {
            // Through a pull request into the rule branch instead of a local commit (change add-direct-push).
            var changed = gym.Release(root, ruleId, status, options.GetValueOrDefault("--model"), options.GetValueOrDefault("--level"), severity, commit: false,
                options.GetValueOrDefault("--reason"));
            output.WriteLine(changed.Message);
            var files = changed.ResultFile.Length == 0 ? new[] { changed.RuleFile } : new[] { changed.RuleFile, changed.ResultFile };
            var published = publish.Publish(CliProject(root), files, changed.Message, "Release by YAAR; completes by itself.");
            output.WriteLine(published.Text);
            return published.Problem is null ? 0 : 1;
        }

        var outcome = gym.Release(root, ruleId, status, options.GetValueOrDefault("--model"),
            options.GetValueOrDefault("--level"), severity, commit, options.GetValueOrDefault("--reason"));
        output.WriteLine(outcome.Message);
        output.WriteLine(outcome.Committed
            ? outcome.ResultFile.Length == 0 ? $"Committed {outcome.RuleFile} (not pushed)." : $"Committed {outcome.RuleFile} and {outcome.ResultFile} (not pushed)."
            : $"Changed {outcome.RuleFile}; not committed.");
        return 0;
    }

    private static int AddCaseCommand(string root, string ruleId, Dictionary<string, string> options, TextWriter output)
    {
        string Required(string name) => options.GetValueOrDefault(name) ?? throw new ArgumentException($"{name} is required");

        var expect = Required("--expect") switch
        {
            "finding" => Expectation.Finding,
            "clean" => Expectation.Clean,
            var other => throw new ArgumentException($"--expect: unknown value '{other}' (expected finding, clean)"),
        };
        int? line = null;
        if (options.TryGetValue("--line", out var text))
        {
            line = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1
                ? number
                : throw new ArgumentException("--line expects a whole number of at least 1");
        }

        var name = Required("--name");
        var file = Required("--file");
        GymService.AddTestCase(root, ruleId, name, expect, file, Required("--from"), line);
        output.WriteLine($"Added case '{name}' to {ruleId} in {ExpectedFindings.RelativePath}.");
        return 0;
    }

    private static bool TryNumber(Dictionary<string, string> options, string name, int fallback, out int value)
    {
        value = fallback;
        return !options.TryGetValue(name, out var text)
            || (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 1);
    }
}
