using System.Text;
using System.Text.Json;
using Yade.Core.Models;

namespace Yade.Core.Gym;

/// <summary>Proposed level and severity with the reason and the rules compared with (design D3).</summary>
public sealed record Classification(string Level, Severity Severity, string Reason, IReadOnlyList<Rule> Similar);

/// <summary>Proposes level and severity against the definitions in <c>yade.json</c> and similar released rules.</summary>
public sealed class GymClassify(ModelGateway gateway)
{
    public const int MaxSimilar = 5;

    /// <summary>Released or observed rules that share the most tags, then the same category; at most 5.</summary>
    public static IReadOnlyList<Rule> Similar(Rule rule, IReadOnlyList<Rule> rules)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(rules);
        return rules
            .Where(r => r.Id != rule.Id && r.Status is RuleStatus.Released or RuleStatus.Observe)
            .Select(r => (Rule: r, Score: (2 * r.Tags.Intersect(rule.Tags, StringComparer.OrdinalIgnoreCase).Count())
                + (r.Category == rule.Category ? 1 : 0)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Rule.Id, StringComparer.Ordinal)
            .Take(MaxSimilar)
            .Select(x => x.Rule)
            .ToList();
    }

    public static string SystemPrompt(YadeConfig config, IReadOnlyList<Rule> similar)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(similar);
        var prompt = new StringBuilder()
            .Append("You classify one code review rule so that all rules of the repository are classified alike.\n")
            .Append("Choose exactly one level and one severity from the definitions below. Compare with the released rules.\n")
            .Append("Answer with one JSON object: {\"level\":\"<id>\",\"severity\":\"<id>\",\"reason\":\"<one sentence>\",\"similar\":[\"<rule id>\"]}\n\n")
            .Append("# Levels\n");
        foreach (var level in config.Levels)
        {
            Describe(prompt, level.Id, config.Definitions.Level(level.Id));
        }

        prompt.Append("\n# Severities\n");
        foreach (var severity in new[] { "critical", "major", "minor" })
        {
            Describe(prompt, severity, config.Definitions.Severity(severity));
        }

        prompt.Append("\n# Released rules\n");
        foreach (var rule in similar)
        {
            prompt.Append("- ").Append(rule.Id).Append(' ').Append(rule.Level).Append(' ').Append(Name(rule.Severity))
                .Append(": ").Append(rule.Title).Append('\n');
        }

        return prompt.ToString();
    }

    public async Task<Classification> ClassifyAsync(Rule rule, YadeConfig config, IReadOnlyList<Rule> rules, ModelInfo model,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(config);
        var similar = Similar(rule, rules);
        var user = new StringBuilder().Append("# Rule ").Append(rule.Id).Append(": ").Append(rule.Title).Append('\n');
        foreach (var (heading, text) in rule.Sections)
        {
            user.Append("\n## ").Append(heading).Append('\n').Append(text).Append('\n');
        }

        var answer = await gateway.RunAsync(model, SystemPrompt(config, similar), user.ToString(), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var level = Text(answer.Json, "level");
        if (!config.Levels.Any(l => l.Id == level))
        {
            throw new InvalidOperationException(
                $"model {model.Id} proposed level '{level}'; configured: {string.Join(", ", config.Levels.Select(l => l.Id))}");
        }

        var severity = Text(answer.Json, "severity") switch
        {
            "critical" => Severity.Critical,
            "major" => Severity.Major,
            "minor" => Severity.Minor,
            var other => throw new InvalidOperationException(
                $"model {model.Id} proposed severity '{other}'; expected critical, major, minor"),
        };
        return new Classification(level, severity, Text(answer.Json, "reason"), similar);
    }

    /// <summary>Lower-case name of a severity as in the rule file.</summary>
    public static string Name(Severity severity) => severity switch
    {
        Severity.Critical => "critical",
        Severity.Major => "major",
        _ => "minor",
    };

    private static void Describe(StringBuilder prompt, string id, Definition definition)
    {
        prompt.Append("- ").Append(id).Append(": ").Append(definition.Text);
        if (definition.Examples.Count > 0)
        {
            prompt.Append(" Examples: ").Append(string.Join("; ", definition.Examples));
        }

        prompt.Append('\n');
    }

    private static string Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
}
