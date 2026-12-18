using System.Text;
using Yade.Core.Gym;

namespace Yade.Core.Docs;

/// <summary>The section <c>## Examples</c> of a rule file: one synthetic bad and one good example, copied from measured
/// dry-run cases (change add-rule-examples, decision 44). It is documentation only: the section never goes into the
/// model prompt and does not change the rule's fingerprint.</summary>
public static class RuleExamples
{
    /// <summary>Heading of the section, without <c>## </c>.</summary>
    public const string Section = "Examples";

    private const string Heading = "## " + Section;

    /// <summary>The first dry-run bad case and the first dry-run good case with files; null where there is none. Cases of
    /// real pull requests hold no code and never become examples.</summary>
    public static (TestCase? Bad, TestCase? Good) Pick(IReadOnlyList<TestCase> cases)
    {
        ArgumentNullException.ThrowIfNull(cases);
        return (cases.FirstOrDefault(c => c.IsDryRun && c.Expect == Expectation.Finding && c.Files.Count > 0),
            cases.FirstOrDefault(c => c.IsDryRun && c.Expect == Expectation.Clean && c.Files.Count > 0));
    }

    /// <summary>Body of the section: <c>### Bad: …</c> and <c>### Good: …</c>, each file as a code block.</summary>
    public static string Render(TestCase bad, TestCase good)
    {
        ArgumentNullException.ThrowIfNull(bad);
        ArgumentNullException.ThrowIfNull(good);
        var text = new StringBuilder();
        Append(text, "Bad", bad);
        text.Append('\n');
        Append(text, "Good", good);
        return text.ToString().TrimEnd('\n') + "\n";
    }

    /// <summary>Writes <paramref name="body"/> as the section: replaces an existing <c>## Examples</c> or appends it at
    /// the end of the file. Keeps the file's line endings.</summary>
    public static string Write(string ruleText, string body)
    {
        ArgumentNullException.ThrowIfNull(ruleText);
        ArgumentNullException.ThrowIfNull(body);
        var newline = ruleText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = ruleText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        var section = new List<string> { Heading, "" };
        section.AddRange(body.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n'));
        section.Add("");
        var (start, end) = Find(lines);
        if (start < 0)
        {
            while (lines.Count > 0 && lines[^1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            lines.Add("");
            lines.AddRange(section);
        }
        else
        {
            lines.RemoveRange(start, end - start);
            lines.InsertRange(start, section);
        }

        return string.Join(newline, lines);
    }

    /// <summary>The lines without the section, as they were before <see cref="Write"/> appended it: a file that ended
    /// with the section ends with one line break again.</summary>
    internal static List<string> Strip(List<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var (start, end) = Find(lines);
        if (start < 0)
        {
            return lines;
        }

        var kept = lines.Take(start).Concat(lines.Skip(end)).ToList();
        if (end >= lines.Count)
        {
            while (kept.Count > 0 && kept[^1].Length == 0)
            {
                kept.RemoveAt(kept.Count - 1);
            }

            kept.Add("");
        }

        return kept;
    }

    /// <summary>True when the rule has the section with a bad and a good example.</summary>
    public static bool IsComplete(Rule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Sections.TryGetValue(Section, out var text)
            && text.Contains("### Bad", StringComparison.Ordinal)
            && text.Contains("### Good", StringComparison.Ordinal);
    }

    /// <summary>Index of the heading and of the first line after the section (next <c>## </c> heading outside code
    /// blocks, or the end); (-1, -1) without the section.</summary>
    private static (int Start, int End) Find(List<string> lines)
    {
        var first = 0;
        if (lines.Count > 0 && lines[0].TrimEnd() == "---")
        {
            var close = lines.FindIndex(1, l => l.TrimEnd() == "---");
            first = close < 0 ? lines.Count : close + 1;
        }

        var start = -1;
        var fenced = false;
        for (var i = first; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                fenced = !fenced;
                continue;
            }

            if (fenced || !line.StartsWith("## ", StringComparison.Ordinal))
            {
                continue;
            }

            if (start >= 0)
            {
                return (start, i);
            }

            if (line[3..].Trim() == Section)
            {
                start = i;
            }
        }

        return start < 0 ? (-1, -1) : (start, lines.Count);
    }

    private static void Append(StringBuilder text, string kind, TestCase testCase)
    {
        text.Append("### ").Append(kind).Append(": ").Append(Title(testCase.Name)).Append("\n\n");
        foreach (var file in testCase.Files)
        {
            text.Append('`').Append(file.Path).Append('`');
            if (testCase.Expect == Expectation.Finding && testCase.Line is { } line && file.Path == testCase.File)
            {
                text.Append(" (line ").Append(line.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(')');
            }

            text.Append("\n\n```").Append(Language(file.Path)).Append('\n')
                .Append(file.Content.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n'))
                .Append("\n```\n\n");
        }
    }

    /// <summary>The case name without its <c>bad:</c> or <c>good:</c> prefix.</summary>
    private static string Title(string name)
    {
        var colon = name.IndexOf(':', StringComparison.Ordinal);
        var prefix = colon < 0 ? "" : name[..colon].Trim();
        return prefix.Equals("bad", StringComparison.OrdinalIgnoreCase) || prefix.Equals("good", StringComparison.OrdinalIgnoreCase)
            ? name[(colon + 1)..].Trim()
            : name.Trim();
    }

    private static string Language(string path) => Path.GetExtension(path).ToUpperInvariant() switch
    {
        ".CS" => "csharp",
        ".TS" or ".TSX" => "typescript",
        ".JS" or ".JSX" => "javascript",
        ".PY" => "python",
        ".JAVA" => "java",
        ".C" or ".H" => "c",
        ".CPP" or ".CC" or ".HPP" => "cpp",
        ".JSON" => "json",
        ".XML" or ".CSPROJ" => "xml",
        ".YML" or ".YAML" => "yaml",
        ".PS1" => "powershell",
        ".SQL" => "sql",
        ".MD" => "markdown",
        _ => "",
    };
}
