using System.Globalization;

namespace Yaar.Core;

/// <summary>How serious a finding of a rule is, field <c>severity</c>.</summary>
public enum Severity
{
    Critical,
    Major,
    Minor,
}

/// <summary>A valid rule read from <c>rules/&lt;category&gt;/&lt;name&gt;.md</c>.</summary>
/// <param name="RelativePath">Path below the rule root with forward slashes, e.g. <c>rules/code/no-silent-catch.md</c>.</param>
/// <param name="Category">Folder below <c>rules/</c>.</param>
/// <param name="Model">The rule's <c>model</c>, or <c>defaultModel</c> of <c>yaar.json</c>.</param>
/// <param name="AppliesTo">Globs of changed files the rule checks; empty means all files.</param>
/// <param name="Sections">Every <c>##</c> section of the body by heading, required and optional ones and any others.</param>
public sealed record Rule(
    string Id,
    string Title,
    string Category,
    string RelativePath,
    bool Enabled,
    string Level,
    Severity Severity,
    RuleStatus Status,
    string Model,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Sources,
    IReadOnlyList<string> AppliesTo,
    IReadOnlyList<string> Sets,
    IReadOnlyDictionary<string, string> Sections)
{
    /// <summary>Fingerprint of the rule text without status, model, level, severity and examples (change rerun-missing-rules):
    /// another one means the model would be asked something else. Null for a rule not read from a file.</summary>
    public string? Version { get; init; }
}

/// <summary>A problem in a rule file or in <c>yaar.json</c>.</summary>
/// <param name="File">Path below the rule root with forward slashes.</param>
/// <param name="Line">Line in the file, 1-based, when known.</param>
public sealed record RuleError(string File, int? Line, string Message)
{
    /// <summary><c>rules/x/y.md:4 severity: unknown value 'high' (expected critical, major, minor)</c>.</summary>
    public override string ToString() => Line is { } line
        ? string.Create(CultureInfo.InvariantCulture, $"{File}:{line} {Message}")
        : $"{File} {Message}";
}

/// <summary>The valid rules and every error found under a rule root.</summary>
public sealed record RuleSet(YaarConfig Config, IReadOnlyList<Rule> Rules, IReadOnlyList<RuleError> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
