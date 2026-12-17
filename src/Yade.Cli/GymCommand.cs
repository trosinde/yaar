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
         "--name", "--expect", "--file", "--from", "--line"];

    private static readonly string[] Flags = ["--no-commit"];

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
            || !TryNumber(options, "--parallel", GymMeasure.DefaultParallel, out var parallel))
        {
            output.WriteLine("error: --runs and --parallel expect a whole number of at least 1");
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
        var key = ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment, store);
        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        var catalog = ModelCatalog.LoadAsync(settings, http, key).GetAwaiter().GetResult();
        var requested = options.TryGetValue("--models", out var list)
            ? list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : null;
        var models = GymMeasure.SelectModels(rule, rules.Config.Gym, requested).Select(catalog.Require).ToList();

        var git = new GitRunner();
        var cache = new RepoCache(new CacheLayout(CacheLayout.ResolveRoot(options.GetValueOrDefault("--cache"), environment)), git);
        var measure = new GymMeasure(new ModelGateway(settings, http, key), cache, git);
        var result = measure.MeasureAsync(rule, cases, models, runs, parallel).GetAwaiter().GetResult();

        foreach (var line in GymReport.Render(result))
        {
            output.WriteLine(line);
        }

        output.WriteLine("Result: " + GymReport.WriteResult(root, result));
        return result.Proposal is null ? 1 : 0;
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
        var key = ApiKey.Read(settings.ApiKeyEnvironmentVariable, environment, store);
        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        var catalog = ModelCatalog.LoadAsync(settings, http, key).GetAwaiter().GetResult();
        var model = catalog.Require(options.GetValueOrDefault("--model") ?? rule.Model);
        var proposal = new GymClassify(new ModelGateway(settings, http, key))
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
            ? $"Committed {outcome.RuleFile} and {outcome.ResultFile} (not pushed)."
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
