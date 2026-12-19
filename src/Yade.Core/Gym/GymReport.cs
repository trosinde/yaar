using System.Globalization;
using System.Text;
using System.Text.Json;
using Yade.Core.Models;

namespace Yade.Core.Gym;

/// <summary>Terminal view and result file of a measurement (design D5).</summary>
public static class GymReport
{
    public const char Hit = '■';
    public const char Miss = '□';

    /// <summary>The run could not ask the model (change fix-gym-transport-errors).</summary>
    public const char NotRun = '×';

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
            if (model.Cases.Count == 0)
            {
                lines.Add($"{model.Model.Id.PadRight(width)}  {model.Note ?? "not measured"}");
                continue;
            }

            var boxes = string.Join("  ", model.Cases.Select(c => c.Case.Name + "  " + Boxes(c)));
            var gate = model.Incomplete ? "incomplete" : "gate 1 " + (model.PassesGate1 ? "passed" : "failed");
            lines.Add(string.Create(CultureInfo.InvariantCulture,
                $"{model.Model.Id.PadRight(width)}  {boxes}  {model.Percent} %  {gate}  {Cost(model.CostUsd)}  {model.MeanSeconds:0.0} s"));
            if (model.Incomplete)
            {
                lines.Add("  " + Incomplete(model.UnavailableRuns));
            }

            if (model.Note is not null)
            {
                lines.Add("  " + model.Note);
            }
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
            : result.Models.Any(m => m.Incomplete)
                ? "Proposal: none (some runs could not reach the model; measure again)"
                : "Proposal: none (no model passed gate 1)");
        return lines;
    }

    /// <summary>A result file as one table for <c>yade gym show</c>: lines above the table, its columns and rows (one per
    /// model: boxes per case, percent, gate 1, cost, mean time) and lines below it.</summary>
    public sealed record ResultTable(IReadOnlyList<string> Above, IReadOnlyList<string> Columns, IReadOnlyList<string[]> Rows, IReadOnlyList<string> Below);

    /// <summary>Reads a result file into a <see cref="ResultTable"/>. When the file has no cost for a model but
    /// <paramref name="prices"/> has its price, the cost is computed from the stored tokens and marked with "≈".</summary>
    public static ResultTable ReadTable(string root, string relativePath, string? title, IReadOnlyDictionary<string, ModelPrice>? prices)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Join(root, relativePath)));
            var json = document.RootElement;
            var models = json.GetProperty("models").EnumerateArray().ToList();
            var caseNames = models.Count == 0
                ? []
                : models.OrderByDescending(m => m.GetProperty("cases").GetArrayLength()).First()
                    .GetProperty("cases").EnumerateArray().Select(c => c.GetProperty("name").GetString()!).ToList();
            var pullRequests = json.TryGetProperty("pullRequestCases", out var pr) ? pr.GetInt32() : 0;
            var kind = pullRequests == 0 ? "dry run only" : string.Create(CultureInfo.InvariantCulture, $"{pullRequests} pull requests");
            var started = DateTimeOffset.Parse(json.GetProperty("started").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
            var runs = json.GetProperty("runs").GetInt32();
            var required = json.GetProperty("requiredHits").GetInt32();
            var above = new List<string>
            {
                string.Create(CultureInfo.InvariantCulture,
                    $"{json.GetProperty("rule").GetString()}{(title is null ? "" : " " + title)} · measured {started.ToLocalTime():yyyy-MM-dd HH:mm} · {caseNames.Count} cases ({kind}) · {runs} runs, gate 1 needs {required} of {runs}"),
                relativePath,
            };
            List<string> columns = ["Model", .. caseNames, "Total", "Gate 1", "Cost USD", "Ø time"];
            var rows = new List<string[]>();
            var below = new List<string>();
            decimal total = 0;
            var totalKnown = true;
            var estimated = false;
            var calls = 0;
            foreach (var model in models)
            {
                var id = model.GetProperty("model").GetString()!;
                var cases = model.GetProperty("cases").EnumerateArray().ToList();
                var allRuns = cases.SelectMany(c => c.GetProperty("runs").EnumerateArray()).ToList();
                calls += allRuns.Count;
                decimal? cost = model.TryGetProperty("costUsd", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetDecimal() : null;
                var mark = "";
                if (cost is null && prices is not null && prices.TryGetValue(id, out var price))
                {
                    cost = allRuns.Sum(r => price.Cost(r.GetProperty("inputTokens").GetInt64(), r.GetProperty("outputTokens").GetInt64()));
                    mark = "≈";
                    estimated = true;
                }

                if (cost is { } known)
                {
                    total += known;
                }
                else
                {
                    totalKnown = false;
                }

                var byName = cases.ToDictionary(cs => cs.GetProperty("name").GetString()!, StringComparer.Ordinal);
                if (model.TryGetProperty("note", out var n) && n.ValueKind == JsonValueKind.String)
                {
                    below.Add(id + ": " + n.GetString());
                }

                var unavailable = allRuns.Count(NotRunIn);
                if (unavailable > 0)
                {
                    below.Add(id + ": " + Incomplete(unavailable));
                }

                rows.Add([
                    id,
                    .. caseNames.Select(name => byName.TryGetValue(name, out var cs)
                        ? string.Concat(cs.GetProperty("runs").EnumerateArray().Select(r => NotRunIn(r) ? NotRun : r.GetProperty("hit").GetBoolean() ? Hit : Miss))
                        : "-"),
                    cases.Count == 0 ? "-" : string.Create(CultureInfo.InvariantCulture, $"{model.GetProperty("percent").GetInt32()} %"),
                    cases.Count == 0 ? "not measured" : unavailable > 0 ? "incomplete" : model.GetProperty("gate1").GetBoolean() ? "passed" : "failed",
                    cost is { } shown ? mark + shown.ToString("0.000", CultureInfo.InvariantCulture) : "unknown",
                    string.Create(CultureInfo.InvariantCulture, $"{model.GetProperty("meanSeconds").GetDouble():0.0} s"),
                ]);
                foreach (var failure in cases
                    .SelectMany(cs => cs.GetProperty("runs").EnumerateArray()
                        .Where(r => r.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
                        .Select(r => $"{id} '{cs.GetProperty("name").GetString()}': {r.GetProperty("error").GetString()}"))
                    .Distinct(StringComparer.Ordinal)
                    .Take(5))
                {
                    below.Add("Failed run " + failure);
                }
            }

            var totalText = totalKnown ? total.ToString("0.000", CultureInfo.InvariantCulture) + " USD" : "unknown (prices missing in the model settings)";
            var note = estimated ? " (≈ from today's prices; the measurement had none)" : "";
            below.Insert(0, string.Create(CultureInfo.InvariantCulture, $"Total cost: {totalText} for {calls} calls{note}"));
            below.Add(json.TryGetProperty("proposal", out var p) && p.ValueKind == JsonValueKind.String
                ? "Proposal: " + p.GetString()
                : models.Any(m => m.GetProperty("cases").EnumerateArray().SelectMany(cs => cs.GetProperty("runs").EnumerateArray()).Any(NotRunIn))
                    ? "Proposal: none (some runs could not reach the model; measure again)"
                    : "Proposal: none (no model passed gate 1)");
            return new ResultTable(above, columns, rows, below);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidOperationException($"{relativePath}: not a result file of yade gym measure", ex);
        }
    }

    /// <summary>All result files of a rule, newest first, as paths below the root.</summary>
    public static IReadOnlyList<string> ResultFiles(string root, string ruleId)
    {
        var folder = Path.Join(root, "evaluation", "results", ruleId);
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal).Reverse()
                .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).ToList()
            : [];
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
        var ruleFile = Path.Join(root, result.Rule.RelativePath);
        var fingerprint = File.Exists(ruleFile) ? GymResults.RuleFingerprint(File.ReadAllText(ruleFile)) : null;
        File.WriteAllText(file, JsonSerializer.Serialize(ToJson(result, fingerprint), JsonOptions));
        return relative;
    }

    internal static object ToJson(MeasureResult result, string? ruleFingerprint = null) => new
    {
        rule = result.Rule.Id,
        ruleFingerprint,
        promptVersion = GymMeasure.PromptVersion,
        started = result.Started.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        runs = result.Runs,
        requiredHits = GymMeasure.RequiredHits(result.Runs),
        pullRequestCases = result.PullRequestCases,
        proposal = result.Proposal?.Model.Id,
        models = result.Models.Select(m => new
        {
            model = m.Model.Id,
            note = m.Note,
            gate1 = m.PassesGate1,
            incomplete = m.Incomplete,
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
                    findings = r.Findings.Select(f => new { file = f.File, line = f.Line, message = f.Message, codeFound = f.Code is not null }),
                    inputTokens = r.InputTokens,
                    outputTokens = r.OutputTokens,
                    costUsd = r.CostUsd,
                    seconds = Math.Round(r.Duration.TotalSeconds, 2),
                    error = r.Error,
                    unavailable = r.Unavailable,
                    corrected = r.Corrected,
                }),
            }),
        }),
    };

    private static string Boxes(CaseResult result)
    {
        var boxes = new StringBuilder(result.Runs.Count);
        foreach (var run in result.Runs)
        {
            boxes.Append(run.Unavailable ? NotRun : run.Hit ? Hit : Miss);
        }

        return boxes.ToString();
    }

    /// <summary>A stored run that could not ask the model; older result files do not have the field.</summary>
    private static bool NotRunIn(JsonElement run) =>
        run.TryGetProperty("unavailable", out var u) && u.ValueKind == JsonValueKind.True;

    private static string Incomplete(int runs) => string.Create(CultureInfo.InvariantCulture,
        $"incomplete: {runs} {(runs == 1 ? "run" : "runs")} could not reach the model ({NotRun}), not counted; measure again");

    private static string Cost(decimal? cost) =>
        cost is { } value ? value.ToString("0.000", CultureInfo.InvariantCulture) + " USD" : "cost unknown";
}
