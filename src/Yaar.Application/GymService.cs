using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Models;

namespace Yaar.Application;

/// <summary>What <c>gym measure</c> should do.</summary>
/// <param name="Models">Model ids to compare; null takes <c>gym.models</c> of <c>yaar.json</c> plus the rule's model.</param>
/// <param name="All">Measure every model fully (no ladder, no early stop).</param>
public sealed record GymMeasureRequest(
    string Root,
    string RuleId,
    IReadOnlyList<string>? Models = null,
    int Runs = GymMeasure.DefaultRuns,
    int Parallel = GymMeasure.DefaultParallel,
    int MaxActive = GymRuns.DefaultMaxActive,
    bool All = false,
    string? ModelsFile = null,
    string? Cache = null,
    string? RunsFolder = null);

/// <summary>Result of preparing a measurement: either a measurement to run, or what stops it. <see cref="Problems"/>
/// are shown as they are, <see cref="Error"/> as the reason.</summary>
public sealed record GymPreparation(GymMeasurement? Measurement, IReadOnlyList<string> Problems, string? Error);

/// <summary>Something happened while a measurement runs. Events arrive one at a time.</summary>
public abstract record GymEvent;

/// <summary>A run finished; <paramref name="Left"/> is the estimated remaining time, null after the last call.</summary>
public sealed record GymRunFinished(GymRunDone Run, int Done, int Total, TimeSpan? Left) : GymEvent;

/// <summary>A pull request case reads its changed files from the cache.</summary>
public sealed record GymCasePreparing(TestCase Case) : GymEvent;

/// <summary>A message of the repository cache (fetching, cloning).</summary>
public sealed record GymCacheMessage(string Message) : GymEvent;

/// <summary>A prepared measurement: rule, cases and models are resolved and the model sources are open. Dispose it.</summary>
public sealed class GymMeasurement : IDisposable
{
    internal GymMeasurement(GymMeasureRequest request, Rule rule, IReadOnlyList<TestCase> cases, IReadOnlyList<ModelInfo> models,
        ModelAccess access, GymRuns runs)
    {
        Request = request;
        Rule = rule;
        Cases = cases;
        Models = models;
        Access = access;
        Runs = runs;
    }

    public GymMeasureRequest Request { get; }

    public Rule Rule { get; }

    public IReadOnlyList<TestCase> Cases { get; }

    public IReadOnlyList<ModelInfo> Models { get; }

    /// <summary>Calls at most: cases × models × runs.</summary>
    public int Total => Cases.Count * Models.Count * Request.Runs;

    internal ModelAccess Access { get; }

    internal GymRuns Runs { get; }

    public void Dispose() => Access.Dispose();
}

/// <summary>Result of <c>gym show</c>: the measurements of a rule (newest first) and, unless listed, the newest as a
/// table.</summary>
public sealed record GymShowResult(IReadOnlyList<string> Files, IReadOnlyList<StoredResult> History, GymReport.ResultTable? Table);

/// <summary>A classification proposal for a rule.</summary>
public sealed record GymClassification(Rule Rule, Classification Proposal);

/// <summary>The gym: measure, show, status, classify, release, add test cases (specs <c>gym-measure</c>,
/// <c>gym-release</c>).</summary>
public sealed class GymService(YaarEnvironment environment)
{
    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>Checks the rule, its cases and the running measurements and opens the model sources.</summary>
    public GymPreparation Prepare(GymMeasureRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var root = request.Root;
        if (!Directory.Exists(root))
        {
            return new GymPreparation(null, [], $"folder not found: {root}");
        }

        var rules = RuleLoader.Load(root);
        var rule = rules.Rules.FirstOrDefault(r => r.Id == request.RuleId);
        if (rule is null)
        {
            return new GymPreparation(null, rules.Errors.Select(e => e.ToString()).ToList(), $"rule '{request.RuleId}' not found or invalid");
        }

        var expected = ExpectedFindings.Load(root);
        if (expected.Errors.Count > 0)
        {
            return new GymPreparation(null, expected.Errors.Select(e => e.ToString()).ToList(), null);
        }

        var cases = expected.For(request.RuleId);
        if (ExpectedFindings.CheckMinimum(request.RuleId, cases, rules.Config.Gym) is { } minimum)
        {
            return new GymPreparation(null, [], minimum);
        }

        // Running measurements first: a refused measurement needs no model source.
        var runs = new GymRuns(GymRuns.ResolveFolder(request.RunsFolder, _environment.Variables));
        var active = runs.List().Where(r => r.IsActive).ToList();
        var full = Path.GetFullPath(root);
        if (active.FirstOrDefault(r => r.Rule == request.RuleId && r.Root == full) is { } same)
        {
            return new GymPreparation(null, [], string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{request.RuleId} is already being measured since {same.Started.ToLocalTime():HH:mm} ({same.Done}/{same.Total} calls); see yaar gym status"));
        }

        if (active.Count >= request.MaxActive)
        {
            return new GymPreparation(null, [], string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{active.Count} measurements are running ({string.Join(", ", active.Select(r => r.Rule))}); at most {request.MaxActive} at once. Wait for one to finish (yaar gym status) or set --max-measurements."));
        }

        var access = _environment.OpenModels(request.ModelsFile);
        try
        {
            var catalog = access.Catalog();
            // Ids of another provider resolve to the same model here; measure each model once (decision 33).
            var models = GymMeasure.SelectModels(rule, rules.Config.Gym, request.Models).Select(catalog.Require).DistinctBy(m => m.Id).ToList();
            return new GymPreparation(new GymMeasurement(request, rule, cases, models, access, runs), [], null);
        }
        catch
        {
            access.Dispose();
            throw;
        }
    }

    /// <summary>Runs the measurement: cheapest model first unless <see cref="GymMeasureRequest.All"/>, the status file
    /// for <c>gym status</c> kept up to date. <paramref name="progress"/> gets one event at a time; <paramref name="cancel"/>
    /// stops it (status "failed", nothing saved).</summary>
    public MeasureResult Run(GymMeasurement measurement, IProgress<GymEvent>? progress = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        var request = measurement.Request;
        var full = Path.GetFullPath(request.Root);
        var total = measurement.Total;
        var started = DateTimeOffset.UtcNow;
        var done = 0;
        var gate = new object();
        void Save(string state, string? proposal = null)
        {
            try
            {
                measurement.Runs.Write(new GymRunStatus(request.RuleId, full, Environment.ProcessId, started, DateTimeOffset.UtcNow, done, total, state, proposal));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // the status file is a convenience; the measurement goes on
            }
        }

        void Finished(GymRunDone run)
        {
            lock (gate)
            {
                done++;
                var elapsed = DateTimeOffset.UtcNow - started;
                TimeSpan? left = done >= total ? null : TimeSpan.FromTicks(elapsed.Ticks / done * (total - done));
                progress?.Report(new GymRunFinished(run, done, total, left));
                Save(GymRuns.Running);
            }
        }

        void Preparing(TestCase testCase)
        {
            if (!testCase.IsDryRun)
            {
                lock (gate)
                {
                    progress?.Report(new GymCasePreparing(testCase));
                }
            }
        }

        Save(GymRuns.Running);
        MeasureResult result;
        try
        {
            var cache = _environment.OpenCache(request.Cache, message =>
            {
                lock (gate)
                {
                    progress?.Report(new GymCacheMessage(message));
                }
            });
            var measure = new GymMeasure(measurement.Access.Gateway(), cache, _environment.Git);
            result = measure.MeasureAsync(measurement.Rule, measurement.Cases, measurement.Models, request.Runs, request.Parallel,
                progress: Finished, preparing: Preparing, ladder: !request.All, stopEarly: !request.All, cancellationToken: cancel).GetAwaiter().GetResult();
        }
        catch
        {
            Save(GymRuns.Failed);
            throw;
        }

        Save(GymRuns.Finished, result.Proposal?.Model.Id ?? "none");
        return result;
    }

    /// <summary>Writes the result file into the rule repository; returns its path.</summary>
    public static string SaveResult(GymMeasurement measurement, MeasureResult result)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        return GymReport.WriteResult(measurement.Request.Root, result);
    }

    /// <summary>The measurements of a rule (newest first); with <paramref name="list"/> all of them, else the newest as
    /// a table with prices from the model settings when they exist.</summary>
    public GymShowResult Show(string root, string ruleId, bool list, string? modelsFile)
    {
        var files = GymReport.ResultFiles(root, ruleId);
        if (files.Count == 0)
        {
            return new GymShowResult(files, [], null);
        }

        var title = RuleLoader.Load(root).Rules.FirstOrDefault(r => r.Id == ruleId)?.Title;
        if (list)
        {
            return new GymShowResult(files, files.Select(f => GymResults.Read(Path.Join(root, f), f)).ToList(), null);
        }

        IReadOnlyDictionary<string, ModelPrice>? prices = null;
        var settingsFile = _environment.ModelSettingsPath(modelsFile);
        if (File.Exists(settingsFile))
        {
            prices = ModelSettings.Load(settingsFile).Prices;
        }

        return new GymShowResult(files, [], GymReport.ReadTable(root, files[0], title, prices));
    }

    /// <summary>Measurements running and those of the last day; with <paramref name="root"/> only that rule folder's.</summary>
    public IReadOnlyList<GymRunStatus> Status(string? root, string? runsFolder)
    {
        var store = new GymRuns(GymRuns.ResolveFolder(runsFolder, _environment.Variables));
        var full = root is null ? null : Path.GetFullPath(root);
        return store.List().Where(r => full is null || r.Root == full).ToList();
    }

    /// <summary>Level and severity proposal with a reason and the most similar released rules (decision 23).</summary>
    public GymClassification Classify(string root, string ruleId, string? model, string? modelsFile)
    {
        var rules = RuleLoader.Load(root);
        var rule = rules.Rules.FirstOrDefault(r => r.Id == ruleId)
            ?? throw new InvalidOperationException($"rule '{ruleId}' not found or invalid");
        using var access = _environment.OpenModels(modelsFile);
        var catalog = access.Catalog();
        var chosen = catalog.Require(model ?? rule.Model);
        var proposal = new GymClassify(access.Gateway())
            .ClassifyAsync(rule, rules.Config, rules.Rules, chosen).GetAwaiter().GetResult();
        return new GymClassification(rule, proposal);
    }

    /// <summary>Sets status, model, level and severity of the rule after gate 1 and gate 2; commits unless told not to.
    /// Before, the rule gets its examples from the synthetic cases (decision 44): <c>released</c> needs a bad and a good
    /// one, <c>observe</c> takes them when they exist. Demoting needs none. When the release fails, the rule file is
    /// restored.</summary>
    public ReleaseOutcome Release(string root, string ruleId, RuleStatus status, string? model, string? level, Severity? severity, bool commit,
        string? reason = null)
    {
        var rule = RuleLoader.Load(root).Rules.FirstOrDefault(r => r.Id == ruleId);
        var demote = status == RuleStatus.Draft || (rule?.Status == RuleStatus.Released && status == RuleStatus.Observe);
        if (rule is null || demote)
        {
            return new GymRelease(_environment.Git).Release(root, ruleId, status, model, level, severity, commit, reason);
        }

        var file = Path.Join(root, rule.RelativePath);
        var original = File.ReadAllText(file);
        var examples = RuleDocsService.WriteExamples(root, ruleId)[0];
        if (status == RuleStatus.Released && examples.Outcome is ExamplesOutcome.MissingBad or ExamplesOutcome.MissingGood or ExamplesOutcome.MissingBoth)
        {
            throw new InvalidOperationException(
                $"{ruleId} has no synthetic {Missing(examples.Outcome)} case with code for the examples (decision 44); add one with yaar gym add-case, measure again, then release");
        }

        try
        {
            return new GymRelease(_environment.Git).Release(root, ruleId, status, model, level, severity, commit, reason);
        }
        catch
        {
            File.WriteAllText(file, original);
            throw;
        }
    }

    private static string Missing(ExamplesOutcome outcome) => outcome switch
    {
        ExamplesOutcome.MissingBad => "bad",
        ExamplesOutcome.MissingGood => "good",
        _ => "bad and good",
    };

    /// <summary>Adds a dry-run case with the content of <paramref name="sourceFile"/> as <paramref name="file"/>.</summary>
    public static void AddTestCase(string root, string ruleId, string name, Expectation expect, string file, string sourceFile, int? line) =>
        AddCase.Add(root, ruleId, name, expect, file, File.ReadAllText(sourceFile), line);
}
