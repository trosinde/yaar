using System.Globalization;
using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Gym;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary><c>yade gym measure</c> (spec <c>gym-measure</c>).</summary>
internal static class GymCommand
{
    private static readonly string[] Options =
        ["--models", "--runs", "--parallel", "--models-file", "--cache", "--status", "--model", "--level", "--severity",
         "--name", "--expect", "--file", "--from", "--line", "--runs-dir", "--max-measurements"];

    private static readonly string[] Flags = ["--no-commit", "--list", "--all"];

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

        try
        {
            switch (positional)
            {
                case ["classify", var classifyRoot, var classifyRule]:
                    return Classify(classifyRoot, classifyRule, options, output, environment, handler, store);
                case ["release", var releaseRoot, var releaseRule]:
                    return Release(releaseRoot, releaseRule, options, output);
                case ["add-case", var caseRoot, var caseRule]:
                    return AddCaseCommand(caseRoot, caseRule, options, output);
                case ["show", var showRoot, var showRule]:
                    return Show(showRoot, showRule, options, output, environment);
                case ["status"]:
                    return Status(null, options, output, environment);
                case ["status", var statusRoot]:
                    return Status(statusRoot, options, output, environment);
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
            return Measure(root, ruleId, options, runs, parallel, output, environment, handler, store);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException
            or HttpRequestException or TaskCanceledException or PlatformNotSupportedException or System.ComponentModel.Win32Exception)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int Measure(
        string root,
        string ruleId,
        Dictionary<string, string> options,
        int runs,
        int parallel,
        TextWriter output,
        Func<string, string?> environment,
        HttpMessageHandler? handler,
        IKeyStore? store)
    {
        if (!Directory.Exists(root))
        {
            output.WriteLine($"error: folder not found: {root}");
            return 1;
        }

        var rules = RuleLoader.Load(root);
        var rule = rules.Rules.FirstOrDefault(r => r.Id == ruleId);
        if (rule is null)
        {
            foreach (var error in rules.Errors)
            {
                output.WriteLine(error.ToString());
            }

            output.WriteLine($"error: rule '{ruleId}' not found or invalid");
            return 1;
        }

        var expected = ExpectedFindings.Load(root);
        if (expected.Errors.Count > 0)
        {
            foreach (var error in expected.Errors)
            {
                output.WriteLine(error.ToString());
            }

            return 1;
        }

        var cases = expected.For(ruleId);
        if (ExpectedFindings.CheckMinimum(ruleId, cases, rules.Config.Gym) is { } minimum)
        {
            output.WriteLine("error: " + minimum);
            return 1;
        }

        var settings = ModelSettings.Load(ModelSettings.ResolvePath(options.GetValueOrDefault("--models-file"), environment));
        var key = ModelAccess.ReadKey(settings, environment, store);
        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        using var access = new ModelAccess(settings, http, key, environment);
        var catalog = access.Catalog();
        var requested = options.TryGetValue("--models", out var list)
            ? list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : null;
        // Ids of another provider resolve to the same model here; measure each model once (decision 33).
        var models = GymMeasure.SelectModels(rule, rules.Config.Gym, requested).Select(catalog.Require).DistinctBy(m => m.Id).ToList();

        var runsStore = new GymRuns(GymRuns.ResolveFolder(options.GetValueOrDefault("--runs-dir"), environment));
        TryNumber(options, "--max-measurements", GymRuns.DefaultMaxActive, out var maxActive);
        var active = runsStore.List().Where(r => r.IsActive).ToList();
        var full = Path.GetFullPath(root);
        if (active.FirstOrDefault(r => r.Rule == ruleId && r.Root == full) is { } same)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"error: {ruleId} is already being measured since {same.Started.ToLocalTime():HH:mm} ({same.Done}/{same.Total} calls); see yade gym status"));
            return 1;
        }

        if (active.Count >= maxActive)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"error: {active.Count} measurements are running ({string.Join(", ", active.Select(r => r.Rule))}); at most {maxActive} at once. Wait for one to finish (yade gym status) or set --max-measurements."));
            return 1;
        }

        var total = cases.Count * models.Count * runs;
        var all = options.ContainsKey("--all");
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"Measuring {rule.Id}: {models.Count} models × {cases.Count} cases × {runs} runs = {(all ? "" : "up to ")}{total} calls, up to {parallel} at once"));
        if (!all)
        {
            output.WriteLine("Cheapest model first; the next only if it fails, a model stops once it cannot pass (--all measures everything).");
        }
        var started = DateTimeOffset.UtcNow;
        var done = 0;
        var gate = new object();
        void Save(string state, string? proposal = null)
        {
            try
            {
                runsStore.Write(new GymRunStatus(ruleId, full, Environment.ProcessId, started, DateTimeOffset.UtcNow, done, total, state, proposal));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // the status file is a convenience; the measurement goes on
            }
        }

        void Progress(GymRunDone run)
        {
            lock (gate)
            {
                done++;
                var elapsed = DateTimeOffset.UtcNow - started;
                var left = done >= total ? "" : " · " + Left(TimeSpan.FromTicks(elapsed.Ticks / done * (total - done)));
                var outcome = run.Unavailable ? "not run (" + run.Error + ")" : run.Error is null ? (run.Hit ? "hit" : "miss") : "miss (" + run.Error + ")";
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"[{done.ToString(CultureInfo.InvariantCulture).PadLeft(total.ToString(CultureInfo.InvariantCulture).Length)}/{total}] {run.Model} · {run.Case} · run {run.Run}/{run.Runs} · {outcome} · {run.Duration.TotalSeconds:0.0} s{left}"));
                output.Flush();
                Save(GymRuns.Running);
            }
        }

        void Preparing(TestCase testCase)
        {
            if (!testCase.IsDryRun)
            {
                lock (gate)
                {
                    output.WriteLine($"Pull request case '{testCase.Name}': reading the changed files from the cache ...");
                    output.Flush();
                }
            }
        }

        Save(GymRuns.Running);
        MeasureResult result;
        try
        {
            var git = new GitRunner();
            var cache = new RepoCache(new CacheLayout(CacheLayout.ResolveRoot(options.GetValueOrDefault("--cache"), environment)), git)
            {
                Log = message =>
                {
                    lock (gate)
                    {
                        output.WriteLine("  " + message);
                        output.Flush();
                    }
                },
            };
            var measure = new GymMeasure(access.Gateway(), cache, git);
            result = measure.MeasureAsync(rule, cases, models, runs, parallel, progress: Progress, preparing: Preparing, ladder: !all, stopEarly: !all).GetAwaiter().GetResult();
        }
        catch
        {
            Save(GymRuns.Failed);
            throw;
        }

        Save(GymRuns.Finished, result.Proposal?.Model.Id ?? "none");
        output.WriteLine();
        foreach (var line in GymReport.Render(result))
        {
            output.WriteLine(line);
        }

        output.WriteLine("Result: " + GymReport.WriteResult(root, result));
        return result.Proposal is null ? 1 : 0;
    }

    private static string Left(TimeSpan left) => left.TotalSeconds < 60
        ? string.Create(CultureInfo.InvariantCulture, $"about {Math.Max(1, (int)Math.Round(left.TotalSeconds))} s left")
        : string.Create(CultureInfo.InvariantCulture, $"about {(int)Math.Ceiling(left.TotalMinutes)} min left");

    /// <summary><c>yade gym show &lt;root&gt; &lt;rule-id&gt; [--list]</c>: the last measurement as one table (boxes per case,
    /// percent, gate 1, cost, time) from its result file; <c>--list</c> lists every measurement of the rule.</summary>
    private static int Show(string root, string ruleId, Dictionary<string, string> options, TextWriter output, Func<string, string?> environment)
    {
        var files = GymReport.ResultFiles(root, ruleId);
        if (files.Count == 0)
        {
            output.WriteLine($"No measurement of {ruleId} yet; run yade gym measure first.");
            return 1;
        }

        var title = RuleLoader.Load(root).Rules.FirstOrDefault(r => r.Id == ruleId)?.Title;
        if (options.ContainsKey("--list"))
        {
            for (var i = 0; i < files.Count; i++)
            {
                var stored = GymResults.Read(Path.Join(root, files[i]), files[i]);
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{i + 1,2}  {stored.Started.ToLocalTime():yyyy-MM-dd HH:mm}  proposal {stored.Proposal ?? "none"}  {string.Join("  ", stored.Models.Select(m => $"{m.Id} {Percent(m)} %"))}"));
            }

            return 0;
        }

        IReadOnlyDictionary<string, ModelPrice>? prices = null;
        var settingsFile = ModelSettings.ResolvePath(options.GetValueOrDefault("--models-file"), environment);
        if (File.Exists(settingsFile))
        {
            prices = ModelSettings.Load(settingsFile).Prices;
        }

        var table = GymReport.ReadTable(root, files[0], title, prices);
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
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{files.Count - 1} older measurements: yade gym show {ruleId} --list"));
        }

        return 0;
    }

    private static int Percent(StoredModel model)
    {
        var runs = model.Cases.Sum(c => c.Runs);
        var right = model.Cases.Sum(c => c.Hits);
        return runs == 0 ? 0 : (int)Math.Round(100.0 * right / runs, MidpointRounding.AwayFromZero);
    }

    /// <summary><c>yade gym status [root]</c>: running measurements and those of the last day, one row each.</summary>
    private static int Status(string? root, Dictionary<string, string> options, TextWriter output, Func<string, string?> environment)
    {
        var store = new GymRuns(GymRuns.ResolveFolder(options.GetValueOrDefault("--runs-dir"), environment));
        var full = root is null ? null : Path.GetFullPath(root);
        var runs = store.List().Where(r => full is null || r.Root == full).ToList();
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

    private static int Classify(
        string root,
        string ruleId,
        Dictionary<string, string> options,
        TextWriter output,
        Func<string, string?> environment,
        HttpMessageHandler? handler,
        IKeyStore? store)
    {
        var rules = RuleLoader.Load(root);
        var rule = rules.Rules.FirstOrDefault(r => r.Id == ruleId)
            ?? throw new InvalidOperationException($"rule '{ruleId}' not found or invalid");
        var settings = ModelSettings.Load(ModelSettings.ResolvePath(options.GetValueOrDefault("--models-file"), environment));
        var key = ModelAccess.ReadKey(settings, environment, store);
        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        using var access = new ModelAccess(settings, http, key, environment);
        var catalog = access.Catalog();
        var model = catalog.Require(options.GetValueOrDefault("--model") ?? rule.Model);
        var proposal = new GymClassify(access.Gateway())
            .ClassifyAsync(rule, rules.Config, rules.Rules, model).GetAwaiter().GetResult();

        output.WriteLine($"{rule.Id} {rule.Title}");
        output.WriteLine($"Proposal: {proposal.Level} {GymClassify.Name(proposal.Severity)} (now: {rule.Level} {GymClassify.Name(rule.Severity)})");
        output.WriteLine("Reason: " + proposal.Reason);
        output.WriteLine("Similar: " + (proposal.Similar.Count == 0
            ? "none"
            : string.Join(", ", proposal.Similar.Select(r => $"{r.Id} ({r.Level} {GymClassify.Name(r.Severity)})"))));
        return 0;
    }

    private static int Release(string root, string ruleId, Dictionary<string, string> options, TextWriter output)
    {
        var status = options.GetValueOrDefault("--status", "observe") switch
        {
            "observe" => RuleStatus.Observe,
            "released" => RuleStatus.Released,
            var other => throw new ArgumentException($"--status: unknown value '{other}' (expected observe, released)"),
        };
        Severity? severity = options.GetValueOrDefault("--severity") switch
        {
            null => null,
            "critical" => Severity.Critical,
            "major" => Severity.Major,
            "minor" => Severity.Minor,
            var other => throw new ArgumentException($"--severity: unknown value '{other}' (expected critical, major, minor)"),
        };

        var outcome = new GymRelease(new GitRunner()).Release(root, ruleId, status, options.GetValueOrDefault("--model"),
            options.GetValueOrDefault("--level"), severity, commit: !options.ContainsKey("--no-commit"));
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
        AddCase.Add(root, ruleId, name, expect, Required("--file"), File.ReadAllText(Required("--from")), line);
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
