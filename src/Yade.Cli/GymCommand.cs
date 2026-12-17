using System.Globalization;
using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Gym;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary><c>yade gym measure</c> (spec <c>gym-measure</c>).</summary>
internal static class GymCommand
{
    private static readonly string[] Options = ["--models", "--runs", "--parallel", "--models-file", "--cache"];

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
            else
            {
                return null;
            }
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

    private static bool TryNumber(Dictionary<string, string> options, string name, int fallback, out int value)
    {
        value = fallback;
        return !options.TryGetValue(name, out var text)
            || (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 1);
    }
}
