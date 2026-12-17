namespace Yade.Core;

/// <summary>Release status of a rule, field <c>status</c> in its rule file.</summary>
public enum RuleStatus
{
    /// <summary>In development; runs locally only when asked for.</summary>
    Draft,

    /// <summary>Passed the gym; runs locally on real pull requests, visible only to the person running it, never comments automatically, never in the pipeline.</summary>
    Observe,

    /// <summary>Sharp: runs everywhere, including the pipeline gate.</summary>
    Released,

    /// <summary>Retired; never runs automatically.</summary>
    Deprecated,
}

/// <summary>Parses the <c>status</c> field of a rule.</summary>
public static class RuleStatusParser
{
    /// <summary>Returns the status for the field value; a missing value means <see cref="RuleStatus.Draft"/>.</summary>
    /// <exception cref="FormatException">The value is not one of draft, observe, released, deprecated.</exception>
    public static RuleStatus Parse(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" or "draft" => RuleStatus.Draft,
        "observe" => RuleStatus.Observe,
        "released" => RuleStatus.Released,
        "deprecated" => RuleStatus.Deprecated,
        _ => throw new FormatException($"Unknown rule status '{value}'. Expected draft, observe, released or deprecated."),
    };
}
