using System.Globalization;
using System.Text;
using System.Text.Json;
using Yaar.Core.Models;

namespace Yaar.Core.Gym;

/// <summary>Findings of one rule on one change, with tokens and cost of all calls.</summary>
/// <param name="Corrected">The model was asked a second time because a finding had no complete reference to the code.</param>
public sealed record RuleAnswer(IReadOnlyList<Finding> Findings, long InputTokens, long OutputTokens, decimal? CostUsd, bool Corrected)
{
    /// <summary>The model had to answer before it had read all it wanted (change fix-lost-rule-answers).</summary>
    public bool LimitReached { get; init; }
}

/// <summary>Asks a model to check one rule on one change. Gym and review use the same call, so a measurement says what a
/// review will do. Findings without a complete reference to the code are sent back to the model exactly once (decision 80).</summary>
public static class RuleCall
{
    /// <summary>Asks the model, checks the code reference of every finding and lets the model correct it once. The number
    /// of findings never changes by the correction: it makes findings clearer, it does not find or drop any.</summary>
    /// <param name="list">Only for a rule that names the tool; null offers <paramref name="tool"/> alone.</param>
    public static async Task<RuleAnswer> AskAsync(
        ModelGateway gateway, ModelInfo model, string system, string user, ReadFileTool tool, ListFolderTool? list = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(tool);
        IReadOnlyList<IReadTool> tools = list is null ? [tool] : [tool, list];
        var first = await gateway.RunAsync(model, system, user, tools, cancellationToken: cancellationToken).ConfigureAwait(false);
        List<CheckedFinding> findings;
        try
        {
            findings = [.. Findings.Parse(first.Json).Select(f => CodeReference.Check(f, tool.Content))];
        }
        catch (Exception ex) when (ModelSpend.Note(ex, first.InputTokens, first.OutputTokens, first.CostUsd))
        {
            throw;
        }

        var open = Enumerable.Range(0, findings.Count).Where(i => findings[i].Missing.Count > 0).ToList();
        if (open.Count == 0)
        {
            return new RuleAnswer([.. findings.Select(f => f.Finding)], first.InputTokens, first.OutputTokens, first.CostUsd, Corrected: false) { LimitReached = first.LimitReached };
        }

        GatewayResult second;
        try
        {
            second = await gateway.RunAsync(model, system, user + "\n" + Request([.. open.Select(i => findings[i])]), tools,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when ((GymMeasure.IsUnavailable(ex) || ex is InvalidOperationException) && !cancellationToken.IsCancellationRequested)
        {
            // The first answer stands; a failed correction must not cost a finding, but what it used counts.
            var spent = ModelSpend.Of(ex) ?? new ModelSpend(0, 0, 0m);
            return new RuleAnswer([.. findings.Select(f => f.Finding)], first.InputTokens + spent.InputTokens, first.OutputTokens + spent.OutputTokens,
                first.CostUsd + spent.CostUsd, Corrected: true) { LimitReached = first.LimitReached };
        }

        var answers = Answers(second.Json);
        if (answers.Count == open.Count)
        {
            foreach (var (index, answer) in open.Zip(answers))
            {
                var old = findings[index];
                var again = CodeReference.Check(answer, tool.Content);
                if (Better(old, again) && SameFile(old.Finding, again.Finding))
                {
                    findings[index] = again;
                }
            }
        }

        return new RuleAnswer([.. findings.Select(f => f.Finding)], first.InputTokens + second.InputTokens,
            first.OutputTokens + second.OutputTokens, first.CostUsd + second.CostUsd, Corrected: true) { LimitReached = first.LimitReached };
    }

    /// <summary>The second question: which findings lack what, and to send exactly these again.</summary>
    internal static string Request(IReadOnlyList<CheckedFinding> open)
    {
        var text = new StringBuilder()
            .Append("You have reviewed this change already. These findings of your answer lack a reference to the code:\n\n");
        for (var i = 0; i < open.Count; i++)
        {
            var finding = open[i].Finding;
            text.Append(string.Create(CultureInfo.InvariantCulture, $"{i + 1}. {finding.File ?? "(no file)"}:{finding.Line} {finding.Message}\n"));
            foreach (var missing in open[i].Missing)
            {
                text.Append("   - ").Append(missing).Append('\n');
            }
        }

        return text.Append("\nAnswer with the same JSON object and exactly these ")
            .Append(open.Count.ToString(CultureInfo.InvariantCulture))
            .Append(" findings in this order, now complete. Add no other finding and leave none out.\n").ToString();
    }

    private static IReadOnlyList<Finding> Answers(JsonElement json)
    {
        try
        {
            return Findings.Parse(json);
        }
        catch (InvalidOperationException)
        {
            return [];
        }
    }

    /// <summary>A real line of the file counts first, then fewer gaps.</summary>
    private static bool Better(CheckedFinding old, CheckedFinding again) =>
        (old.Finding.Code is null) == (again.Finding.Code is null)
            ? again.Missing.Count < old.Missing.Count
            : again.Finding.Code is not null;

    /// <summary>The corrected finding is about the same file; a finding without a file may get one.</summary>
    private static bool SameFile(Finding old, Finding again) =>
        old.File is null || (again.File is not null && Findings.SameFile(again.File, old.File));
}
