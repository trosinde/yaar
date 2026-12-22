using System.Globalization;
using System.Text.Json;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>Groups the findings of a review that have one cause (change add-finding-groups): what is certain without a model, the rest
/// with one small call per pull request – no diff, no files. It never throws because of the model and never loses a finding.</summary>
public sealed class FindingGroupService(YaarEnvironment environment)
{
    /// <summary>Tokens of an answer per finding asked, for the estimate.</summary>
    private const int AnswerTokensPerFinding = 15;

    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>The review with its groups and the calls of this time, null when no model was asked. Switched off in <c>yaar.json</c> the
    /// review stays as it is.</summary>
    public (ReviewResult Review, GroupingRun? Run) Group(ReviewResult review, YaarConfig config, string? modelsFile = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(config);
        if (!config.Grouping.Enabled)
        {
            return (review, null);
        }

        var certain = FindingGroups.Certain(review.Findings);
        var questions = FindingGroups.Questions(review.Findings, certain);
        var (answered, run) = questions.Count > 0 && (config.Grouping.Model ?? config.DefaultModel) is { } model ? Ask(questions, model, modelsFile, cancel) : ([], null);
        var grouped = review with { Groups = FindingGroups.Join(review.Findings, certain, answered) };
        return run is null ? (grouped, null) : (grouped with
        {
            Grouping = run.After(review.Grouping),
            CostUsd = run.Calls == 0 ? review.CostUsd : review.CostUsd + run.CostUsd,
        }, run);
    }

    /// <summary>The calls and the cost of grouping <paramref name="reviews"/> afterwards.</summary>
    public CostEstimate Estimate(IReadOnlyList<ReviewResult> reviews, YaarConfig config, string? modelsFile = null)
    {
        ArgumentNullException.ThrowIfNull(reviews);
        ArgumentNullException.ThrowIfNull(config);
        var packages = reviews.SelectMany(r => FindingGroups.Questions(r.Findings, FindingGroups.Certain(r.Findings))).ToList();
        if (packages.Count == 0 || (config.Grouping.Model ?? config.DefaultModel) is not { } model)
        {
            return new CostEstimate(0, null, 0);
        }

        ModelPrice? price;
        try
        {
            price = _environment.LoadModelSettings(modelsFile).Prices.GetValueOrDefault(model);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or JsonException)
        {
            price = null;
        }

        // Four characters are about one token.
        var input = packages.Sum(p => (long)(FindingGroups.SystemPrompt.Length + FindingGroups.UserPrompt(p).Length) / 4);
        var output = packages.Sum(p => (long)p.Count * AnswerTokensPerFinding);
        return price is null ? new CostEstimate(packages.Count, null, 0, packages.Count) : new CostEstimate(packages.Count, price.Cost(input, output), 0);
    }

    private (IReadOnlyList<FindingGroup> Groups, GroupingRun Run) Ask(IReadOnlyList<IReadOnlyList<ReviewFinding>> questions, string model, string? modelsFile, CancellationToken cancel)
    {
        var groups = new List<FindingGroup>();
        var calls = 0;
        long input = 0;
        long output = 0;
        decimal? cost = 0m;
        string? problem = null;
        try
        {
            using var access = _environment.OpenModels(modelsFile);
            var info = access.Catalog().Require(model);
            var gateway = access.Gateway();
            foreach (var package in questions)
            {
                try
                {
                    var answer = gateway.RunAsync(info, FindingGroups.SystemPrompt, FindingGroups.UserPrompt(package), cancellationToken: cancel).GetAwaiter().GetResult();
                    Count(answer.InputTokens, answer.OutputTokens, answer.CostUsd);
                    groups.AddRange(FindingGroups.Read(answer.Json, package));
                }
                catch (Exception ex) when (Failed(ex) && !cancel.IsCancellationRequested)
                {
                    problem = ex.Message;
                    if (ModelSpend.Of(ex) is { } spent)
                    {
                        Count(spent.InputTokens, spent.OutputTokens, spent.CostUsd);
                    }
                }
            }
        }
        catch (Exception ex) when (Failed(ex) && !cancel.IsCancellationRequested)
        {
            // No key, no such model, no answer: the findings stay single and the review is saved.
            problem = ex.Message;
        }

        return (groups, new GroupingRun(model, calls, input, output, cost, problem is null ? null : "findings not grouped: " + problem));

        void Count(long tokensIn, long tokensOut, decimal? usd)
        {
            calls++;
            input += tokensIn;
            output += tokensOut;
            cost += usd;
        }
    }

    private static bool Failed(Exception ex) => ex is InvalidOperationException or ArgumentException or HttpRequestException or IOException or UnauthorizedAccessException
        or TaskCanceledException or JsonException;

    /// <summary>" · 3 findings to decide" when groups make it fewer than there are, and why grouping failed; else empty.</summary>
    public static string Note(ReviewResult review)
    {
        ArgumentNullException.ThrowIfNull(review);
        var entries = FindingGroups.Fold<TriageDecision>(review, _ => null).Count;
        return (entries < review.Findings.Count ? " · " + FindingGroups.CountText(entries) : "")
            + (review.Grouping?.Problem is { } problem ? " · " + problem : "");
    }

    /// <summary>"3 reviews", "1 review".</summary>
    public static string ReviewsText(int reviews) => string.Create(CultureInfo.InvariantCulture, $"{reviews} {(reviews == 1 ? "review" : "reviews")}");

    /// <summary>"3 reviews grouped: 41 findings are now 18 to decide · 0.012 USD.", with the problem when a model call failed.</summary>
    public static string Summary(IReadOnlyList<ReviewResult> grouped)
    {
        ArgumentNullException.ThrowIfNull(grouped);
        var findings = grouped.Sum(r => r.Findings.Count);
        var entries = grouped.Sum(r => FindingGroups.Fold<TriageDecision>(r, _ => null).Count);
        var problem = grouped.Select(r => r.Grouping?.Problem).FirstOrDefault(p => p is not null);
        return string.Create(CultureInfo.InvariantCulture, $"{ReviewsText(grouped.Count)} grouped: {findings} findings are now {entries} to decide")
            + (problem is null ? "." : " · " + problem);
    }
}
