using System.Text.Json;

namespace Yaar.Core.Gym;

/// <summary>One finding of a model answer (design D3).</summary>
/// <param name="Code">The quoted line (decision 80); after <see cref="CodeReference.Check"/> the real line of the file, or null
/// when the quote does not stand in it.</param>
public sealed record Finding(string? File, int? Line, string Message, string? Fix = null, string? Code = null);

/// <summary>Findings format and hit check (design D3, D4). Shared with the local review.</summary>
public static class Findings
{
    /// <summary>Lines a finding may be away from the expected line.</summary>
    public const int LineTolerance = 3;

    public const string Format = """{"findings":[{"file":"<path>","line":<number>,"code":"<text>","message":"<text>","fix":"<text>"}]}""";

    /// <summary>Reads <c>findings</c> of the model answer; throws when the list is missing.</summary>
    public static IReadOnlyList<Finding> Parse(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Object
            || !answer.TryGetProperty("findings", out var list)
            || list.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("model answer has no findings list");
        }

        var result = new List<Finding>();
        foreach (var item in list.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.Object))
        {
            var file = item.TryGetProperty("file", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
            int? line = item.TryGetProperty("line", out var l) && l.ValueKind == JsonValueKind.Number && l.TryGetInt32(out var n) ? n : null;
            var message = item.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString()! : "";
            var fix = item.TryGetProperty("fix", out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;
            var code = item.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
            result.Add(new Finding(file, line, message, fix, code));
        }

        return result;
    }

    /// <summary>Bad case: a finding in the expected file (and near the expected line). Good case: no finding.</summary>
    public static bool IsHit(TestCase testCase, IReadOnlyList<Finding> findings)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        ArgumentNullException.ThrowIfNull(findings);
        if (testCase.Expect == Expectation.Clean)
        {
            return findings.Count == 0;
        }

        return findings.Any(f =>
            f.File is not null
            && testCase.File is not null
            && SameFile(f.File, testCase.File)
            && (testCase.Line is null || (f.Line is { } line && Math.Abs(line - testCase.Line.Value) <= LineTolerance)));
    }

    /// <summary>Paths match when equal or one ends with <c>/</c> plus the other (models add <c>b/</c> or a folder).</summary>
    internal static bool SameFile(string reported, string expected)
    {
        var a = CaseInput.Normalize(reported);
        var b = CaseInput.Normalize(expected);
        return a.Equals(b, StringComparison.OrdinalIgnoreCase)
            || a.EndsWith("/" + b, StringComparison.OrdinalIgnoreCase)
            || b.EndsWith("/" + a, StringComparison.OrdinalIgnoreCase);
    }
}
