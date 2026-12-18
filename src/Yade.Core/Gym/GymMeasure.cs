using System.Diagnostics;
using System.Text;
using Yade.Core.Cache;
using Yade.Core.Models;

namespace Yade.Core.Gym;

/// <summary>One run of one case with one model.</summary>
/// <param name="Error">Message of a failed call; such a run is a miss.</param>
public sealed record RunResult(
    bool Hit, IReadOnlyList<Finding> Findings, long InputTokens, long OutputTokens, decimal? CostUsd, TimeSpan Duration, string? Error);

/// <summary>All runs of one case with one model.</summary>
public sealed record CaseResult(TestCase Case, IReadOnlyList<RunResult> Runs)
{
    public int Hits => Runs.Count(r => r.Hit);
}

/// <summary>All cases of one model, gate 1 and cost (design D4).</summary>
public sealed record ModelResult(ModelInfo Model, IReadOnlyList<CaseResult> Cases, int RequiredHits)
{
    private IEnumerable<RunResult> AllRuns => Cases.SelectMany(c => c.Runs);

    /// <summary>Every bad case hit in at least <see cref="RequiredHits"/> runs.</summary>
    public bool PassesGate1 =>
        Cases.Any(c => c.Case.Expect == Expectation.Finding)
        && Cases.Where(c => c.Case.Expect == Expectation.Finding).All(c => c.Hits >= RequiredHits);

    /// <summary>No finding on any good case (a hit on a good case means it stayed clean).</summary>
    public bool PassesGate2 => Cases.Where(c => c.Case.Expect == Expectation.Clean).All(c => c.Hits == c.Runs.Count);

    /// <summary>Why the model was stopped early or not measured (change add-gym-ladder); null when measured fully.</summary>
    public string? Note { get; init; }

    public int Percent
    {
        get
        {
            var runs = AllRuns.Count();
            return runs == 0 ? 0 : (int)Math.Round(100.0 * AllRuns.Count(r => r.Hit) / runs, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>Sum of the estimated costs; null when the model has no price.</summary>
    public decimal? CostUsd => Model.Price is null ? null : AllRuns.Sum(r => r.CostUsd ?? 0m);

    public decimal? CostPerRun => CostUsd is { } cost && AllRuns.Any() ? cost / AllRuns.Count() : null;

    public double MeanSeconds => AllRuns.Any() ? AllRuns.Average(r => r.Duration.TotalSeconds) : 0;
}

/// <summary>Result of <c>yade gym measure</c> for one rule.</summary>
public sealed record MeasureResult(Rule Rule, int Runs, IReadOnlyList<TestCase> Cases, IReadOnlyList<ModelResult> Models, DateTimeOffset Started)
{
    public int PullRequestCases => Cases.Count(c => !c.IsDryRun);

    /// <summary>The cheapest fully measured model that passes gate 1 (unknown cost last), or null. Gate 2 is checked
    /// on release, which names the good case.</summary>
    public ModelResult? Proposal => Models
        .Where(m => m.Note is null && m.PassesGate1)
        .OrderBy(m => m.CostPerRun ?? decimal.MaxValue)
        .ThenBy(m => m.Model.Id, StringComparer.Ordinal)
        .FirstOrDefault();
}

/// <summary>Measures a rule against its cases with several models (spec <c>gym-measure</c>, design D2 and D4).</summary>
public sealed class GymMeasure(ModelGateway gateway, RepoCache? cache = null, GitRunner? git = null)
{
    public const int DefaultRuns = 5;
    public const int DefaultParallel = 4;

    private static readonly string[] PromptSections =
        ["Objective", "Instructions", "Pass when", "Fail when", "Do not flag", "Context", "Finding"];

    /// <summary>Hits a bad case needs: <c>ceil(0.8 × runs)</c>, i.e. 4 of 5.</summary>
    public static int RequiredHits(int runs) => (int)Math.Ceiling(runs * 0.8);

    /// <summary>Models to measure, first match wins: <paramref name="requested"/>; else <c>gym.models</c> plus the
    /// rule's model; else the rule's model.</summary>
    public static IReadOnlyList<string> SelectModels(Rule rule, GymSettings gym, IReadOnlyList<string>? requested)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(gym);
        if (requested is { Count: > 0 })
        {
            return requested.Distinct(StringComparer.Ordinal).ToList();
        }

        return gym.Models.Count > 0
            ? gym.Models.Append(rule.Model).Distinct(StringComparer.Ordinal).ToList()
            : [rule.Model];
    }

    /// <summary>System prompt: the rule and the findings format (design D2).</summary>
    public static string SystemPrompt(Rule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var prompt = new StringBuilder()
            .Append("You review a code change against one rule. Report only violations of this rule.\n")
            .Append("Answer with one JSON object: ").Append(Findings.Format).Append('\n')
            .Append("Use an empty list when the change follows the rule. Line numbers refer to the new version of the file.\n")
            .Append("You may call read_file to read more of a file of the change.\n\n")
            .Append("# Rule ").Append(rule.Id).Append(": ").Append(rule.Title).Append('\n');
        foreach (var section in PromptSections.Where(rule.Sections.ContainsKey))
        {
            prompt.Append("\n## ").Append(section).Append('\n').Append(rule.Sections[section]).Append('\n');
        }

        return prompt.ToString();
    }

    public async Task<MeasureResult> MeasureAsync(
        Rule rule,
        IReadOnlyList<TestCase> cases,
        IReadOnlyList<ModelInfo> models,
        int runs = DefaultRuns,
        int parallel = DefaultParallel,
        Action<GymRunDone>? progress = null,
        Action<TestCase>? preparing = null,
        bool ladder = false,
        bool stopEarly = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentOutOfRangeException.ThrowIfLessThan(runs, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(parallel, 1);

        var started = DateTimeOffset.UtcNow;
        var system = SystemPrompt(rule);
        if (ladder || stopEarly)
        {
            return await MeasureStepwiseAsync(rule, cases, models, runs, parallel, ladder, stopEarly, system, started, progress, preparing, cancellationToken)
                .ConfigureAwait(false);
        }

        var perModel = models.ToDictionary(m => m.Id, _ => new List<CaseResult>(), StringComparer.Ordinal);
        using var gate = new SemaphoreSlim(parallel);
        foreach (var testCase in cases)
        {
            preparing?.Invoke(testCase);
            using var input = CreateInput(rule, testCase);
            var user = "Change:\n```diff\n" + input.Diff + "```\n";
            var perCase = models.Select(async model => (model.Id, Runs: await Task.WhenAll(Enumerable.Range(0, runs)
                .Select(async run =>
                {
                    var result = await RunAsync(model, testCase, system, user, input.ReadTool, gate, cancellationToken).ConfigureAwait(false);
                    progress?.Invoke(new GymRunDone(model.Id, testCase.Name, run + 1, runs, result.Hit, result.Error, result.Duration));
                    return result;
                })).ConfigureAwait(false)));
            foreach (var (id, results) in await Task.WhenAll(perCase).ConfigureAwait(false))
            {
                perModel[id].Add(new CaseResult(testCase, results));
            }
        }

        return new MeasureResult(rule, runs, cases,
            models.Select(m => new ModelResult(m, perModel[m.Id], RequiredHits(runs))).ToList(), started);
    }

    /// <summary>Models ordered by price per million tokens (input plus output), unknown price last.</summary>
    public static IReadOnlyList<ModelInfo> CheapestFirst(IEnumerable<ModelInfo> models) =>
        [.. models.OrderBy(m => m.Price is { } p ? p.InputPerMillion + p.OutputPerMillion : decimal.MaxValue).ThenBy(m => m.Id, StringComparer.Ordinal)];

    /// <summary>The outcome can no longer pass: a bad case missed more often than gate 1 allows, or a finding on a good
    /// case (gate 2). Returns the reason, else null.</summary>
    public static string? Failed(IReadOnlyList<CaseResult> cases, int requiredHits)
    {
        ArgumentNullException.ThrowIfNull(cases);
        if (cases.FirstOrDefault(c => c.Case.Expect == Expectation.Finding && c.Hits < requiredHits) is { } bad)
        {
            return string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"stopped early: '{bad.Case.Name}' hit {bad.Hits} of {bad.Runs.Count}, gate 1 needs {requiredHits}");
        }

        return cases.FirstOrDefault(c => c.Case.Expect == Expectation.Clean && c.Hits < c.Runs.Count) is { } good
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"stopped early: finding on good case '{good.Case.Name}' in {good.Runs.Count - good.Hits} of {good.Runs.Count} runs (gate 2)")
            : null;
    }

    /// <summary>One model after the other (cheapest first with <paramref name="ladder"/>), each case with all runs.
    /// With <paramref name="stopEarly"/> a model stops as soon as its result can no longer pass; with
    /// <paramref name="ladder"/> the remaining models are not measured once one passed both gates.</summary>
    private async Task<MeasureResult> MeasureStepwiseAsync(
        Rule rule, IReadOnlyList<TestCase> cases, IReadOnlyList<ModelInfo> models, int runs, int parallel, bool ladder, bool stopEarly,
        string system, DateTimeOffset started, Action<GymRunDone>? progress, Action<TestCase>? preparing, CancellationToken cancellationToken)
    {
        var required = RequiredHits(runs);
        var order = ladder ? CheapestFirst(models) : models;
        using var inputs = new PreparedInputs();
        var results = new List<ModelResult>();
        using var gate = new SemaphoreSlim(parallel);
        string? passed = null;
        foreach (var model in order)
        {
            if (passed is not null)
            {
                results.Add(new ModelResult(model, [], required) { Note = $"not measured: cheaper model {passed} passed" });
                continue;
            }

            var caseResults = new List<CaseResult>();
            string? note = null;
            foreach (var testCase in cases)
            {
                if (stopEarly && Failed(caseResults, required) is { } reason)
                {
                    note = reason;
                    break;
                }

                var prepared = inputs.Get(testCase, () =>
                {
                    preparing?.Invoke(testCase);
                    return CreateInput(rule, testCase);
                });

                var runResults = await Task.WhenAll(Enumerable.Range(0, runs).Select(async run =>
                {
                    var result = await RunAsync(model, testCase, system, prepared.User, prepared.Input.ReadTool, gate, cancellationToken).ConfigureAwait(false);
                    progress?.Invoke(new GymRunDone(model.Id, testCase.Name, run + 1, runs, result.Hit, result.Error, result.Duration));
                    return result;
                })).ConfigureAwait(false);
                caseResults.Add(new CaseResult(testCase, runResults));
            }

            if (note is null && stopEarly && caseResults.Count < cases.Count && Failed(caseResults, required) is { } last)
            {
                note = last;
            }

            var modelResult = new ModelResult(model, caseResults, required) { Note = note };
            results.Add(modelResult);
            if (ladder && note is null && modelResult.PassesGate1 && modelResult.PassesGate2)
            {
                passed = model.Id;
            }
        }

        // Keep the order the models were asked for in the view.
        var ordered = models.Select(m => results.First(r => r.Model.Id == m.Id)).ToList();
        return new MeasureResult(rule, runs, cases, ordered, started);
    }

    /// <summary>Case inputs built once per measurement and shared by all models; disposed together.</summary>
    private sealed class PreparedInputs : IDisposable
    {
        private readonly Dictionary<TestCase, (CaseInput Input, string User)> _inputs = [];

        public (CaseInput Input, string User) Get(TestCase testCase, Func<CaseInput> create)
        {
            if (!_inputs.TryGetValue(testCase, out var prepared))
            {
                var input = create();
                prepared = (input, "Change:\n```diff\n" + input.Diff + "```\n");
                _inputs[testCase] = prepared;
            }

            return prepared;
        }

        public void Dispose()
        {
            foreach (var (input, _) in _inputs.Values)
            {
                input.Dispose();
            }
        }
    }

    private CaseInput CreateInput(Rule rule, TestCase testCase) => testCase.IsDryRun
        ? CaseInput.DryRun(testCase, rule.AppliesTo)
        : CaseInput.PullRequest(testCase, rule.AppliesTo,
            cache ?? throw new InvalidOperationException("pull request cases need the repository cache"),
            git ?? new GitRunner());

    private async Task<RunResult> RunAsync(
        ModelInfo model, TestCase testCase, string system, string user, IReadTool tool, SemaphoreSlim gate,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var watch = Stopwatch.StartNew();
        try
        {
            var answer = await gateway.RunAsync(model, system, user, [tool], cancellationToken: cancellationToken).ConfigureAwait(false);
            var findings = Findings.Parse(answer.Json);
            return new RunResult(Findings.IsHit(testCase, findings), findings, answer.InputTokens, answer.OutputTokens,
                answer.CostUsd, watch.Elapsed, null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            return new RunResult(false, [], 0, 0, null, watch.Elapsed, ex.Message);
        }
        finally
        {
            gate.Release();
        }
    }
}
