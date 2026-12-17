using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Yade.Core.Gym;

/// <summary>Terminal view and result file of a measurement (design D5).</summary>
public static class GymReport
{
    public const char Hit = '■';
    public const char Miss = '□';

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Header, one line per model, failed runs, proposal.</summary>
    public static IReadOnlyList<string> Render(MeasureResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var lines = new List<string>();
        var kind = result.PullRequestCases == 0
            ? "dry run only"
            : string.Create(CultureInfo.InvariantCulture, $"{result.PullRequestCases} pull requests");
        lines.Add(string.Create(CultureInfo.InvariantCulture,
            $"{result.Rule.Id} {result.Rule.Title} · {result.Cases.Count} cases ({kind}) · {result.Runs} runs"));

        var width = result.Models.Count == 0 ? 0 : result.Models.Max(m => m.Model.Id.Length);
        foreach (var model in result.Models)
        {
            var boxes = string.Join("  ", model.Cases.Select(c => c.Case.Name + "  " + Boxes(c)));
            lines.Add(string.Create(CultureInfo.InvariantCulture,
                $"{model.Model.Id.PadRight(width)}  {boxes}  {model.Percent} %  gate 1 {(model.PassesGate1 ? "passed" : "failed")}  {Cost(model.CostUsd)}  {model.MeanSeconds:0.0} s"));
            foreach (var failure in model.Cases
                .SelectMany(c => c.Runs.Where(r => r.Error is not null).Select(r => $"'{c.Case.Name}': {r.Error}"))
                .Distinct(StringComparer.Ordinal)
                .Take(5))
            {
                lines.Add("  failed run " + failure);
            }
        }

        lines.Add(result.Proposal is { } proposal
            ? "Proposal: " + proposal.Model.Id
            : "Proposal: none (no model passed gate 1)");
        return lines;
    }

    /// <summary>Writes <c>evaluation/results/&lt;rule-id&gt;/&lt;yyyyMMdd-HHmmss&gt;.json</c>; returns the path below the root.</summary>
    public static string WriteResult(string root, MeasureResult result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(result);
        var relative = string.Create(CultureInfo.InvariantCulture,
            $"evaluation/results/{result.Rule.Id}/{result.Started.UtcDateTime:yyyyMMdd-HHmmss}.json");
        var file = Path.Join(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(ToJson(result), JsonOptions));
        return relative;
    }

    internal static object ToJson(MeasureResult result) => new
    {
        rule = result.Rule.Id,
        started = result.Started.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        runs = result.Runs,
        requiredHits = GymMeasure.RequiredHits(result.Runs),
        pullRequestCases = result.PullRequestCases,
        proposal = result.Proposal?.Model.Id,
        models = result.Models.Select(m => new
        {
            model = m.Model.Id,
            gate1 = m.PassesGate1,
            percent = m.Percent,
            costUsd = m.CostUsd,
            meanSeconds = Math.Round(m.MeanSeconds, 2),
            cases = m.Cases.Select(c => new
            {
                name = c.Case.Name,
                expect = c.Case.Expect == Expectation.Finding ? "finding" : "clean",
                hits = c.Hits,
                runs = c.Runs.Select(r => new
                {
                    hit = r.Hit,
                    findings = r.Findings.Select(f => new { file = f.File, line = f.Line, message = f.Message }),
                    inputTokens = r.InputTokens,
                    outputTokens = r.OutputTokens,
                    costUsd = r.CostUsd,
                    seconds = Math.Round(r.Duration.TotalSeconds, 2),
                    error = r.Error,
                }),
            }),
        }),
    };

    private static string Boxes(CaseResult result)
    {
        var boxes = new StringBuilder(result.Runs.Count);
        foreach (var run in result.Runs)
        {
            boxes.Append(run.Hit ? Hit : Miss);
        }

        return boxes.ToString();
    }

    private static string Cost(decimal? cost) =>
        cost is { } value ? value.ToString("0.000", CultureInfo.InvariantCulture) + " USD" : "cost unknown";
}
