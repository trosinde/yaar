using System.Text.RegularExpressions;

namespace Yaar.Core.Gym;

/// <summary>A finding after the check of its code reference.</summary>
/// <param name="Finding">The finding; <see cref="Gym.Finding.Code"/> is the real line of the file, or null when the quoted
/// line does not stand in it, and the line number follows the quote.</param>
/// <param name="Missing">What the reference lacks, in words for the model; empty when it is complete.</param>
public sealed record CheckedFinding(Finding Finding, IReadOnlyList<string> Missing);

/// <summary>Checks without a model whether a finding speaks about its place in the code (decision 80): the quoted line stands
/// in the file, message and fix are there, and one of them names something of the code around the line.</summary>
public static partial class CodeReference
{
    /// <summary>Lines before and after the quoted line whose names count.</summary>
    public const int Window = 3;

    /// <summary>A quote shorter than this must be the whole line, not a part of it.</summary>
    private const int ShortestPart = 6;

    /// <summary>Words of common languages that are no names.</summary>
    private static readonly HashSet<string> _keywords = new(StringComparer.Ordinal)
    {
        "abstract", "and", "async", "await", "base", "bool", "boolean", "break", "byte", "case", "catch", "char", "class", "const",
        "continue", "decimal", "default", "delegate", "delete", "double", "else", "enum", "event", "explicit", "export", "extends",
        "false", "final", "finally", "float", "for", "foreach", "from", "function", "get", "goto", "implements", "implicit", "import",
        "init", "int", "interface", "internal", "let", "lock", "long", "namespace", "new", "not", "null", "nullptr", "object",
        "operator", "out", "override", "package", "params", "private", "protected", "public", "readonly", "record", "ref", "required",
        "return", "sbyte", "sealed", "set", "short", "sizeof", "static", "string", "struct", "super", "switch", "template", "this",
        "throw", "throws", "true", "try", "typedef", "typeof", "uint", "ulong", "unsafe", "ushort", "using", "value", "var", "virtual",
        "void", "volatile", "when", "where", "while", "with", "yield",
    };

    /// <summary>Checks one finding against the file it names; <paramref name="read"/> gives the text of a file of the
    /// change, or null when there is none.</summary>
    public static CheckedFinding Check(Finding finding, Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(finding);
        ArgumentNullException.ThrowIfNull(read);
        var missing = new List<string>();
        var lines = finding.File is null ? null : Lines(finding.File, read);
        int? place = null;
        if (finding.File is null)
        {
            missing.Add("\"file\" is missing");
        }
        else if (lines is null)
        {
            missing.Add($"the change has no file '{finding.File}'");
        }
        else if (Quote(finding.Code) is not { } quote)
        {
            missing.Add("\"code\" is missing; copy the line");
        }
        else
        {
            place = Find(lines, quote, finding.Line);
            if (place is null)
            {
                missing.Add($"the line in \"code\" does not stand in '{finding.File}'; copy it unchanged");
            }
        }

        if (string.IsNullOrWhiteSpace(finding.Message))
        {
            missing.Add("\"message\" is missing");
        }

        if (string.IsNullOrWhiteSpace(finding.Fix))
        {
            missing.Add("\"fix\" is missing");
        }

        if (lines is not null && place is { } at && !NamesCode(lines, at, finding.Message + "\n" + finding.Fix))
        {
            missing.Add("\"message\" and \"fix\" name nothing of the code at this place");
        }

        return new CheckedFinding(
            finding with { Code = place is { } found ? lines![found - 1].Trim() : null, Line = place ?? finding.Line }, missing);
    }

    private static string[]? Lines(string file, Func<string, string?> read)
    {
        var text = Read(file, read);
        if (text is null && (file.StartsWith("a/", StringComparison.Ordinal) || file.StartsWith("b/", StringComparison.Ordinal)))
        {
            // Some models copy the path with the prefix of the diff.
            text = Read(file[2..], read);
        }

        return text?.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
    }

    private static string? Read(string file, Func<string, string?> read)
    {
        try
        {
            return read(file);
        }
        catch (ArgumentException)
        {
            // The path leaves the repository: no file of the change.
            return null;
        }
    }

    /// <summary>The first line of the quote that has a letter or digit; null when there is none.</summary>
    private static string? Quote(string? code) =>
        code?.Split('\n').Select(Squeeze).FirstOrDefault(l => l.Any(char.IsLetterOrDigit) && !l.StartsWith("```", StringComparison.Ordinal));

    private static string Squeeze(string line) =>
        string.Join(' ', line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Number of the line that is the quote, the one nearest to <paramref name="line"/>; null when it does not stand
    /// in the file. A whole line wins over a part of one, the plain quote over one without the marks of diff or read tool.</summary>
    private static int? Find(string[] lines, string quote, int? line)
    {
        var squeezed = lines.Select(Squeeze).ToList();
        string[] quotes = [quote, quote.TrimStart('+', '-').TrimStart(), LineNumber().Replace(quote, ""), quote.Trim('`')];
        foreach (var candidate in quotes.Distinct(StringComparer.Ordinal).Where(q => q.Length > 0))
        {
            var found = Nearest(squeezed, l => l == candidate, line)
                ?? (candidate.Length < ShortestPart ? null : Nearest(squeezed, l => l.Contains(candidate, StringComparison.Ordinal), line));
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static int? Nearest(List<string> lines, Func<string, bool> matches, int? line)
    {
        var found = Enumerable.Range(1, lines.Count).Where(n => matches(lines[n - 1])).ToList();
        return found.Count == 0 ? null : line is { } wanted ? found.MinBy(n => Math.Abs((long)n - wanted)) : found[0];
    }

    /// <summary>The text names something of the code around the line; true when the code has no names.</summary>
    private static bool NamesCode(string[] lines, int line, string text)
    {
        var names = lines.Skip(line - 1 - Window).Take(Math.Min(line - 1, Window) + 1 + Window)
            .SelectMany(l => Name().Matches(NoCode().Replace(l, " ")).Select(m => m.Value))
            .Where(n => !_keywords.Contains(n))
            .ToHashSet(StringComparer.Ordinal);
        return names.Count == 0 || Name().Matches(text).Any(m => names.Contains(m.Value));
    }

    [GeneratedRegex(@"[\p{L}_]\w{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    /// <summary>String literals and line comments: words there are prose, not names.</summary>
    [GeneratedRegex(@"""[^""]*""|//.*$", RegexOptions.CultureInvariant)]
    private static partial Regex NoCode();

    /// <summary>The number the read tool puts before a line.</summary>
    [GeneratedRegex(@"^\d+: ?", RegexOptions.CultureInvariant)]
    private static partial Regex LineNumber();
}
