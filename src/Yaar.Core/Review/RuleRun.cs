namespace Yaar.Core.Review;

/// <summary>What happened to one rule in a review (change add-rule-usage-stats).</summary>
public enum RuleOutcome
{
    /// <summary>No changed file matches <c>applies_to</c>; the model was not asked.</summary>
    NotApplicable,

    /// <summary>The model was asked and found nothing.</summary>
    Checked,

    /// <summary>The model was asked and found at least one problem.</summary>
    Finding,

    /// <summary>The model could not be asked or did not answer usably.</summary>
    Error,
}

/// <summary>One rule in one review: outcome, number of findings, model, tokens and cost of its call.</summary>
/// <param name="Seconds">Time of the rule's model call, retries included (change add-performance-reporting); null for a rule
/// that was not asked and in reviews saved before.</param>
public sealed record RuleRun(
    string RuleId, RuleOutcome Outcome, int Findings, string? Model, long InputTokens, long OutputTokens, decimal? CostUsd,
    double? Seconds = null);
