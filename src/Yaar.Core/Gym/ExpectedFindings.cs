using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Yaar.Core.Cache;

namespace Yaar.Core.Gym;

/// <summary>The cases of all rules in <c>evaluation/expected-findings.md</c> and <c>evaluation/feedback/</c>, and every error
/// found.</summary>
public sealed record ExpectedFindingsFile(IReadOnlyDictionary<string, IReadOnlyList<TestCase>> Cases, IReadOnlyList<RuleError> Errors)
{
    public IReadOnlyList<TestCase> For(string ruleId) => Cases.GetValueOrDefault(ruleId) ?? [];
}

/// <summary>Reads <c>evaluation/expected-findings.md</c> (spec <c>gym-measure</c>, design D1).</summary>
public static partial class ExpectedFindings
{
    public const string RelativePath = "evaluation/expected-findings.md";

    /// <summary>Cases from reviews, one file per decision below a folder per rule, in the same format (change
    /// explain-false-positives): several people never change the same file.</summary>
    public const string FeedbackFolder = "evaluation/feedback";

    /// <summary>The indent of every line of a text of several lines below <c>- reason: |</c> (change
    /// change-finding-decision-area, D8).</summary>
    public const string TextIndent = "    ";

    /// <summary>The fields that may hold a text of several lines.</summary>
    private static readonly string[] TextFields = ["reason", "finding"];

    [GeneratedRegex(@"^- ([A-Za-z][A-Za-z0-9_-]*):\s*(.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex FieldPattern();

    [GeneratedRegex("^[0-9a-f]{40}([0-9a-f]{24})?$", RegexOptions.CultureInvariant)]
    private static partial Regex CommitPattern();

    /// <summary>Reads the file and the feedback below <paramref name="root"/>; missing files mean no cases. The same case
    /// reported by two people counts once.</summary>
    public static ExpectedFindingsFile Load(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        var file = Path.Join(root, RelativePath);
        var main = File.Exists(file)
            ? Parse(File.ReadAllLines(file))
            : new ExpectedFindingsFile(new Dictionary<string, IReadOnlyList<TestCase>>(), []);
        var feedback = FeedbackFiles(root);
        if (feedback.Count == 0)
        {
            return main;
        }

        var errors = main.Errors.ToList();
        var cases = main.Cases.ToDictionary(c => c.Key, c => c.Value.ToList(), StringComparer.Ordinal);
        foreach (var relative in feedback)
        {
            var parsed = Parse(File.ReadAllLines(Path.Join(root, relative)));
            errors.AddRange(parsed.Errors.Select(e => e with { File = relative }));
            foreach (var testCase in parsed.Cases.Values.SelectMany(c => c))
            {
                if (!cases.TryGetValue(testCase.RuleId, out var list))
                {
                    cases[testCase.RuleId] = list = [];
                }

                if (!list.Exists(c => c.Name == testCase.Name))
                {
                    list.Add(testCase);
                }
            }
        }

        return new ExpectedFindingsFile(cases.ToDictionary(c => c.Key, c => (IReadOnlyList<TestCase>)c.Value, StringComparer.Ordinal), errors);
    }

    /// <summary>The feedback files of one rule or of all, as paths below <paramref name="root"/> with <c>/</c>.</summary>
    public static IReadOnlyList<string> FeedbackFiles(string root, string? ruleId = null)
    {
        var folder = ruleId is null ? Path.Join(root, FeedbackFolder) : Path.Join(root, FeedbackFolder, ruleId);
        return !Directory.Exists(folder) ? []
            : [.. Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).Order(StringComparer.Ordinal)];
    }

    /// <summary>Parses the lines of the file.</summary>
    public static ExpectedFindingsFile Parse(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var errors = new List<RuleError>();
        var cases = new Dictionary<string, List<TestCase>>(StringComparer.Ordinal);
        string? rule = null;
        Draft? draft = null;
        StringBuilder? block = null;
        var blockLine = 0;

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].TrimEnd('\r');
            var number = i + 1;
            if (block is null && draft is not null && FieldPattern().Match(line) is { Success: true } textField
                && textField.Groups[2].Value.Trim() == "|" && TextFields.Contains(textField.Groups[1].Value.ToLowerInvariant()))
            {
                var (text, last) = IndentedText(lines, i + 1);
                draft.AddField(textField.Groups[1].Value.ToLowerInvariant(), text, number);
                i = last;
                continue;
            }

            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                if (block is null)
                {
                    block = new StringBuilder();
                    blockLine = number;
                }
                else
                {
                    draft?.AddBlock(block.ToString(), blockLine, errors);
                    block = null;
                }

                continue;
            }

            if (block is not null)
            {
                block.Append(line).Append('\n');
                continue;
            }

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Finish(draft, cases, errors);
                draft = null;
                rule = line[3..].Trim();
            }
            else if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                Finish(draft, cases, errors);
                draft = null;
                if (rule is null)
                {
                    errors.Add(Error(number, $"case '{line[4..].Trim()}' is not below a rule heading ## <id>"));
                }
                else
                {
                    draft = new Draft(rule, line[4..].Trim(), number);
                }
            }
            else if (draft is not null && FieldPattern().Match(line) is { Success: true } field)
            {
                draft.AddField(field.Groups[1].Value.ToLowerInvariant(), field.Groups[2].Value.Trim(), number);
            }
        }

        if (block is not null)
        {
            errors.Add(Error(blockLine, "code block is not closed"));
        }

        Finish(draft, cases, errors);
        return new ExpectedFindingsFile(
            cases.ToDictionary(c => c.Key, c => (IReadOnlyList<TestCase>)c.Value, StringComparer.Ordinal),
            errors);
    }

    /// <summary>The lines below <c>- field: |</c> from <paramref name="start"/>: every line indented by
    /// <see cref="TextIndent"/>, empty lines between them included. Returns the text without the indent and the index of
    /// its last line.</summary>
    private static (string Text, int Last) IndentedText(IReadOnlyList<string> lines, int start)
    {
        var text = new List<string>();
        var last = start - 1;
        for (var i = start; i < lines.Count; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (line.StartsWith(TextIndent, StringComparison.Ordinal))
            {
                text.Add(line[TextIndent.Length..].TrimEnd());
                last = i;
            }
            else if (line.Trim().Length == 0)
            {
                text.Add("");
            }
            else
            {
                break;
            }
        }

        // Empty lines after the text belong to the file, not to the text.
        var count = last - start + 1;
        return (string.Join('\n', text.Take(Math.Max(0, count))).Trim('\n'), last);
    }

    /// <summary>Null when the rule has enough cases, else the message.</summary>
    public static string? CheckMinimum(string ruleId, IReadOnlyList<TestCase> cases, GymSettings gym)
    {
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(gym);
        var bad = cases.Count(c => c.Expect == Expectation.Finding);
        var good = cases.Count(c => c.Expect == Expectation.Clean);
        return bad >= gym.MinBadCases && good >= gym.MinGoodCases
            ? null
            : string.Create(CultureInfo.InvariantCulture,
                $"{ruleId} needs at least {gym.MinBadCases} bad and {gym.MinGoodCases} good case (found {bad} bad, {good} good)");
    }

    private static RuleError Error(int line, string message) => new(RelativePath, line, message);

    private static void Finish(Draft? draft, Dictionary<string, List<TestCase>> cases, List<RuleError> errors)
    {
        if (draft?.Build(errors) is not { } testCase)
        {
            return;
        }

        if (!cases.TryGetValue(testCase.RuleId, out var list))
        {
            cases[testCase.RuleId] = list = [];
        }

        if (list.Exists(c => c.Name == testCase.Name))
        {
            errors.Add(Error(testCase.SourceLine, $"case '{testCase.Name}': duplicate name in {testCase.RuleId}"));
            return;
        }

        list.Add(testCase);
    }

    /// <summary>A case while it is read.</summary>
    private sealed class Draft(string rule, string name, int line)
    {
        private readonly Dictionary<string, (string Value, int Line)> _fields = new(StringComparer.Ordinal);
        private readonly List<CaseFile> _files = [];
        private string? _pendingFile;
        private string? _firstFile;
        private int _errorsBefore = -1;

        public void AddField(string key, string value, int number)
        {
            if (key == "file")
            {
                _pendingFile = value;
                _firstFile ??= value;
            }

            _fields.TryAdd(key, (value, number));
        }

        public void AddBlock(string content, int number, List<RuleError> errors)
        {
            if (_pendingFile is null)
            {
                errors.Add(Error(number, $"case '{name}': code block without a preceding - file: line"));
                return;
            }

            _files.Add(new CaseFile(_pendingFile, content));
            _pendingFile = null;
        }

        public TestCase? Build(List<RuleError> errors)
        {
            _errorsBefore = errors.Count;
            var expect = Expect(errors);
            var lineNumber = LineNumber(errors);
            var pullRequest = PullRequest(errors);

            foreach (var file in _files.Where(f => !IsRelative(f.Path)))
            {
                errors.Add(Error(line, $"case '{name}': file '{file.Path}' must be a relative path inside the change"));
            }

            if (pullRequest is not null && _files.Count > 0)
            {
                errors.Add(Error(line, $"case '{name}': has both code blocks and a pull request"));
            }
            else if (pullRequest is null && _files.Count == 0 && !_fields.ContainsKey("repo"))
            {
                errors.Add(Error(line, $"case '{name}': needs code blocks or a pull request (repo, ref, base, head)"));
            }

            if (expect == Expectation.Finding && _firstFile is null)
            {
                errors.Add(Error(line, $"case '{name}': expect finding needs - file:"));
            }

            return errors.Count == _errorsBefore && expect is { } e
                ? new TestCase(rule, name, e, _firstFile, lineNumber, _files, pullRequest, line, Text("reason"), Text("finding"))
                : null;
        }

        private string? Text(string key) => _fields.TryGetValue(key, out var field) && field.Value.Length > 0 ? field.Value : null;

        private Expectation? Expect(List<RuleError> errors)
        {
            if (!_fields.TryGetValue("expect", out var expect))
            {
                errors.Add(Error(line, $"case '{name}': missing expect"));
                return null;
            }

            switch (expect.Value)
            {
                case "finding":
                    return Expectation.Finding;
                case "clean":
                    return Expectation.Clean;
                default:
                    errors.Add(Error(expect.Line, $"case '{name}': expect: unknown value '{expect.Value}' (expected finding, clean)"));
                    return null;
            }
        }

        private int? LineNumber(List<RuleError> errors)
        {
            if (!_fields.TryGetValue("line", out var value))
            {
                return null;
            }

            if (int.TryParse(value.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1)
            {
                return number;
            }

            errors.Add(Error(value.Line, $"case '{name}': line: expected a whole number of at least 1"));
            return null;
        }

        private PullRequestRef? PullRequest(List<RuleError> errors)
        {
            if (!_fields.TryGetValue("repo", out var repo))
            {
                return null;
            }

            var before = errors.Count;
            try
            {
                RepoCache.ParseUrl(repo.Value);
            }
            catch (ArgumentException ex)
            {
                errors.Add(Error(repo.Line, $"case '{name}': repo: {ex.Message}"));
            }

            var gitRef = Required("ref", errors);
            if (gitRef is not null && (gitRef.StartsWith('-') || gitRef.Any(char.IsWhiteSpace)))
            {
                errors.Add(Error(_fields["ref"].Line, $"case '{name}': ref: invalid value '{gitRef}'"));
            }

            var baseCommit = Commit("base", errors);
            var head = Commit("head", errors);
            return errors.Count == before ? new PullRequestRef(repo.Value, gitRef!, baseCommit!, head!) : null;
        }

        private string? Required(string key, List<RuleError> errors)
        {
            if (_fields.TryGetValue(key, out var value) && value.Value.Length > 0)
            {
                return value.Value;
            }

            errors.Add(Error(line, $"case '{name}': missing {key} (a pull request case needs repo, ref, base, head)"));
            return null;
        }

        private string? Commit(string key, List<RuleError> errors)
        {
            var value = Required(key, errors);
            if (value is null)
            {
                return null;
            }

            var commit = value.ToLowerInvariant();
            if (CommitPattern().IsMatch(commit))
            {
                return commit;
            }

            errors.Add(Error(_fields[key].Line, $"case '{name}': {key}: expected a full commit id (40 hex characters)"));
            return null;
        }

        private static bool IsRelative(string path) =>
            path.Length > 0
            && !Path.IsPathRooted(path)
            && !path.StartsWith('/')
            && !path.Replace('\\', '/').Split('/').Contains("..");
    }
}
