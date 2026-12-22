using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Yaar.Core;

/// <summary>Reads every rule below <c>&lt;root&gt;/rules/</c> and collects all errors (spec <c>rule-format</c>,
/// design D3 to D5).</summary>
public static partial class RuleLoader
{
    public const string RulesFolder = "rules";

    internal static readonly string[] RequiredFields = ["id", "title", "enabled", "level", "severity", "tags", "sources"];
    internal static readonly string[] RequiredSections = ["Objective", "Instructions", "Pass when", "Fail when", "Finding"];

    [GeneratedRegex("^[A-Z][A-Z0-9]*-[0-9]{3,}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    /// <summary>Loads the rules of the rule repository at <paramref name="root"/>. Only rules without any error are
    /// returned; a rule with an error is reported in <see cref="RuleSet.Errors"/> instead.</summary>
    public static RuleSet Load(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        var errors = new List<RuleError>();
        var config = YaarConfig.Load(root, errors);
        var folder = Path.Join(root, RulesFolder);
        if (!Directory.Exists(folder))
        {
            errors.Add(new RuleError(RulesFolder + "/", null, "folder not found"));
            return new RuleSet(config, [], errors);
        }

        var read = new List<(Rule Rule, int IdLine)>();
        var files = Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            var before = errors.Count;
            var rule = new RuleFile(relative, File.ReadAllLines(file), config, errors).Read();
            if (rule is not null && errors.Count == before)
            {
                read.Add(rule.Value);
            }
        }

        var duplicates = read.GroupBy(r => r.Rule.Id, StringComparer.Ordinal)
            .Select(g => g.ToList())
            .Where(g => g.Count > 1)
            .ToList();
        foreach (var group in duplicates)
        {
            var paths = string.Join(", ", group.Select(r => r.Rule.RelativePath));
            foreach (var (rule, line) in group)
            {
                errors.Add(new RuleError(rule.RelativePath, line, $"id: duplicate '{rule.Id}' in {paths}"));
            }
        }

        var duplicateIds = duplicates.Select(g => g[0].Rule.Id).ToHashSet(StringComparer.Ordinal);
        var rules = read.Select(r => r.Rule).Where(r => !duplicateIds.Contains(r.Id)).ToList();
        return new RuleSet(config, rules, errors);
    }

    /// <summary>One rule file; adds its errors to the shared list.</summary>
    private sealed class RuleFile(string path, string[] lines, YaarConfig config, List<RuleError> errors)
    {
        private readonly Dictionary<string, YamlNode> _fields = new(StringComparer.Ordinal);

        public (Rule Rule, int IdLine)? Read()
        {
            if (lines.Length == 0 || lines[0].TrimEnd() != "---")
            {
                Error(null, "missing front matter (the file must start with a line ---)");
                return null;
            }

            var end = Array.FindIndex(lines, 1, l => l.TrimEnd() == "---");
            if (end < 0)
            {
                Error(1, "front matter is not closed (missing second line ---)");
                return null;
            }

            if (!ParseFrontMatter(string.Join('\n', lines[1..end])))
            {
                return null;
            }

            foreach (var field in RequiredFields.Where(f => !_fields.ContainsKey(f)))
            {
                Error(1, $"{field}: missing");
            }

            var id = Text("id");
            if (id is not null && !IdPattern().IsMatch(id))
            {
                Error(LineOf("id"), $"id: '{id}' does not match <CATEGORY>-<NNN>, e.g. API-001");
            }

            var title = Text("title");
            var enabled = Enabled();
            var level = Level();
            Severity? severity = Choice("severity", ["critical", "major", "minor"]) switch
            {
                "critical" => Severity.Critical,
                "major" => Severity.Major,
                "minor" => Severity.Minor,
                _ => null,
            };
            RuleStatus? status = RuleStatus.Draft;
            if (_fields.ContainsKey("status"))
            {
                var value = Choice("status", ["draft", "observe", "released", "deprecated"]);
                status = value is null ? null : RuleStatusParser.Parse(value);
            }
            var tags = TextList("tags", required: true, minItems: 0);
            var sources = TextList("sources", required: true, minItems: 1);
            var appliesTo = TextList("applies_to", required: false, minItems: 0) ?? [];
            var sets = TextList("sets", required: false, minItems: 0) ?? [];
            var model = Model();

            if (enabled is false && status is RuleStatus.Observe or RuleStatus.Released)
            {
                Error(LineOf("status"), $"enabled: false contradicts status: {Text("status")} (a disabled rule can only be draft or deprecated)");
            }

            var sections = Body(end + 1, title);
            var category = Category();

            if (id is null || title is null || enabled is null || level is null || severity is null || status is null
                || tags is null || sources is null || model is null || category is null)
            {
                return null;
            }

            var rule = new Rule(id, title, category, path, enabled.Value, level, severity.Value, status.Value, model,
                tags, sources, appliesTo, sets, sections) { Version = Gym.GymResults.RuleFingerprint(string.Join('\n', lines)) };
            return (rule, LineOf("id") ?? 1);
        }

        private bool ParseFrontMatter(string yaml)
        {
            var stream = new YamlStream();
            try
            {
                using var reader = new StringReader(yaml);
                stream.Load(reader);
            }
            catch (YamlException ex)
            {
                Error(FileLine(ex.Start), "invalid YAML: " + YamlMessage(ex));
                return false;
            }

            if (stream.Documents.Count == 0 || stream.Documents[0].RootNode is not YamlMappingNode map)
            {
                Error(2, "front matter: expected fields such as id: API-001");
                return false;
            }

            foreach (var (key, value) in map.Children)
            {
                if (key is YamlScalarNode { Value: { } name })
                {
                    _fields[name] = value;
                }
                else
                {
                    Error(FileLine(key.Start), "front matter: field names must be plain text");
                }
            }

            return true;
        }

        private string? Category()
        {
            var parts = path.Split('/');
            if (parts.Length < 3)
            {
                Error(null, $"must be in a category folder, e.g. {RulesFolder}/code/{parts[^1]}");
                return null;
            }

            return parts[1];
        }

        /// <summary>A required or optional text field; reports a wrong shape. Missing required fields are reported
        /// once, by <see cref="Read"/>.</summary>
        private string? Text(string field)
        {
            if (!_fields.TryGetValue(field, out var node) || IsNull(node))
            {
                return null;
            }

            if (node is YamlScalarNode { Value: { } value } && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }

            Error(FileLine(node.Start), $"{field}: expected text");
            return null;
        }

        private string? Choice(string field, string[] allowed)
        {
            var value = Text(field);
            if (value is null)
            {
                return null;
            }

            if (Array.IndexOf(allowed, value) >= 0)
            {
                return value;
            }

            Error(LineOf(field), $"{field}: unknown value '{value}' (expected {string.Join(", ", allowed)})");
            return null;
        }

        private bool? Enabled()
        {
            if (!_fields.TryGetValue("enabled", out var node))
            {
                return null;
            }

            if (node is YamlScalarNode { Style: ScalarStyle.Plain, Value: { } value })
            {
                if (value.Equals("true", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (value.Equals("false", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            Error(FileLine(node.Start), "enabled: expected true or false");
            return null;
        }

        private string? Level()
        {
            var level = Text("level");
            if (level is null || config.Levels.Any(l => l.Id == level))
            {
                return level;
            }

            Error(LineOf("level"), $"level: unknown value '{level}' (expected {string.Join(", ", config.Levels.Select(l => l.Id))})");
            return null;
        }

        private string? Model()
        {
            if (_fields.TryGetValue("model", out var node) && !IsNull(node))
            {
                return Text("model");
            }

            if (config.DefaultModel is null)
            {
                Error(1, $"model: missing, and {YaarConfig.FileName} has no defaultModel");
            }

            return config.DefaultModel;
        }

        private List<string>? TextList(string field, bool required, int minItems)
        {
            if (!_fields.TryGetValue(field, out var node) || IsNull(node))
            {
                return required ? null : [];
            }

            if (node is not YamlSequenceNode sequence
                || sequence.Children.Any(c => c is not YamlScalarNode { Value: { } v } || string.IsNullOrWhiteSpace(v)))
            {
                Error(FileLine(node.Start), $"{field}: expected a list of text, e.g. [a, b]");
                return null;
            }

            if (sequence.Children.Count < minItems)
            {
                Error(FileLine(node.Start), $"{field}: expected at least one entry");
                return null;
            }

            return sequence.Children.Select(c => ((YamlScalarNode)c).Value!.Trim()).ToList();
        }

        /// <summary>Checks the title heading and the required sections; returns every <c>##</c> section.</summary>
        private Dictionary<string, string> Body(int start, string? title)
        {
            var sections = new Dictionary<string, string>(StringComparer.Ordinal);
            var first = Array.FindIndex(lines, start, l => !string.IsNullOrWhiteSpace(l));
            if (first < 0 || !lines[first].StartsWith("# ", StringComparison.Ordinal))
            {
                Error(first < 0 ? null : first + 1, "body: must start with a heading # <title>");
            }
            else if (title is not null && lines[first][2..].Trim() != title)
            {
                Error(first + 1, $"body: heading '{lines[first][2..].Trim()}' differs from title '{title}'");
            }

            string? current = null;
            var text = new List<string>();
            var fenced = false;
            for (var i = Math.Max(first, start); i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    fenced = !fenced;
                }

                if (!fenced && line.StartsWith("## ", StringComparison.Ordinal))
                {
                    Add();
                    current = line[3..].Trim();
                    text.Clear();
                }
                else if (current is not null)
                {
                    text.Add(line);
                }
            }

            Add();
            foreach (var section in RequiredSections.Where(s => !sections.ContainsKey(s)))
            {
                Error(null, $"missing section '{section}'");
            }

            return sections;

            void Add()
            {
                if (current is not null)
                {
                    sections.TryAdd(current, string.Join('\n', text).Trim());
                }
            }
        }

        private int? LineOf(string field) => _fields.TryGetValue(field, out var node) ? FileLine(node.Start) : null;

        private static bool IsNull(YamlNode node) =>
            node is YamlScalarNode { Style: ScalarStyle.Plain, Value: null or "" or "~" or "null" };

        /// <summary>YAML lines are 1-based and start below the first line <c>---</c>.</summary>
        private static int FileLine(Mark mark) => (int)mark.Line + 1;

        private static string YamlMessage(YamlException ex)
        {
            var message = ex.InnerException?.Message ?? ex.Message;
            var cut = message.IndexOf("): ", StringComparison.Ordinal);
            return cut < 0 ? message : message[(cut + 3)..];
        }

        private void Error(int? line, string message) => errors.Add(new RuleError(path, line, message));
    }
}
