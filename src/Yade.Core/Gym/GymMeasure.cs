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

    /// <summary>The cheapest model that passes gate 1 (unknown cost last), or null.</summary>
    public ModelResult? Proposal => Models
        .Where(m => m.PassesGate1)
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
        CancellationToken cancellationToken = default,
        Action<GymRunDone>? progress = null,
        Action<TestCase>? preparing = null)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentOutOfRangeException.ThrowIfLessThan(runs, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(parallel, 1);

        var started = DateTimeOffset.UtcNow;
        var system = SystemPrompt(rule);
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
