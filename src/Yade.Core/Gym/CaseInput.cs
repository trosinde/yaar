using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Yade.Core.Cache;
using Yade.Core.Models;

namespace Yade.Core.Gym;

/// <summary>What the model gets for one case: the change as a unified diff and a read tool (design D2).</summary>
public sealed class CaseInput : IDisposable
{
    private readonly CacheLease? _lease;

    private CaseInput(string diff, IReadTool readTool, CacheLease? lease)
    {
        Diff = diff;
        ReadTool = readTool;
        _lease = lease;
    }

    public string Diff { get; }

    public IReadTool ReadTool { get; }

    /// <summary>Dry run: every file as a new file. Files outside <paramref name="appliesTo"/> are left out.</summary>
    public static CaseInput DryRun(TestCase testCase, IReadOnlyList<string> appliesTo)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        var files = testCase.Files.Where(f => Glob.Matches(appliesTo, f.Path)).ToList();
        var diff = new StringBuilder();
        foreach (var file in files)
        {
            var lines = SplitLines(file.Content);
            diff.Append("--- /dev/null\n+++ b/").Append(file.Path).Append('\n');
            diff.Append(string.Create(CultureInfo.InvariantCulture, $"@@ -0,0 +1,{lines.Count} @@\n"));
            foreach (var line in lines)
            {
                diff.Append('+').Append(line).Append('\n');
            }
        }

        var contents = files.ToDictionary(f => Normalize(f.Path), f => f.Content, StringComparer.Ordinal);
        return new CaseInput(diff.ToString(), new ReadFileTool(path => contents.GetValueOrDefault(Normalize(path))), null);
    }

    /// <summary>Pull request: <c>git diff base head</c> of the files in <paramref name="appliesTo"/>, read tool on the
    /// worktree of <c>head</c>.</summary>
    public static CaseInput PullRequest(TestCase testCase, IReadOnlyList<string> appliesTo, RepoCache cache, GitRunner git)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(git);
        var pr = testCase.PullRequest ?? throw new ArgumentException("not a pull request case", nameof(testCase));
        var lease = cache.Checkout(pr.Repo, pr.Ref, pr.Head);
        try
        {
            var changed = git.Check(lease.WorkingCopy, "diff", "--name-only", "--no-renames", pr.Base, pr.Head)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(f => Glob.Matches(appliesTo, f))
                .ToList();
            var diff = changed.Count == 0
                ? ""
                : git.Check(lease.WorkingCopy, ["diff", "--no-color", "--no-renames", "--unified=3", pr.Base, pr.Head, "--", .. changed]) + "\n";
            var root = Path.GetFullPath(lease.WorkingCopy);
            return new CaseInput(diff, new ReadFileTool(path => ReadInside(root, path)), lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public void Dispose() => _lease?.Dispose();

    internal static string Normalize(string path)
    {
        var normalized = path.Replace('\\', '/').Trim();
        while (normalized.StartsWith("./", StringComparison.Ordinal))
        {
            normalized = normalized[2..];
        }

        return normalized.TrimStart('/');
    }

    private static List<string> SplitLines(string content)
    {
        var lines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        if (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }

    /// <summary>Reads a file of the working copy; paths outside it are refused.</summary>
    internal static string? ReadInside(string root, string path)
    {
        var full = Path.GetFullPath(Path.Join(root, Normalize(path)));
        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"path '{path}' is outside the working copy");
        }

        return File.Exists(full) ? File.ReadAllText(full) : null;
    }
}

/// <summary>Read tool <c>read_file(path, startLine, endLine)</c>: numbered lines of one file.</summary>
public sealed class ReadFileTool(Func<string, string?> read) : IReadTool
{
    public const int MaxLines = 400;

    public string Name => "read_file";

    public string Description => "Read lines of a file of the change. Returns numbered lines.";

    public string ParametersSchema => """
        {
          "type": "object",
          "properties": {
            "path": { "type": "string", "description": "Path relative to the repository root" },
            "startLine": { "type": "integer", "minimum": 1 },
            "endLine": { "type": "integer", "minimum": 1 }
          },
          "required": ["path"]
        }
        """;

    public string Execute(JsonElement arguments)
    {
        var path = arguments.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String
            ? p.GetString()!
            : throw new ArgumentException("path is required");
        var text = read(path) ?? throw new ArgumentException($"file not found: {path}");
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var start = Math.Max(1, Number(arguments, "startLine") ?? 1);
        var end = Math.Min(lines.Length, Number(arguments, "endLine") ?? start + MaxLines - 1);
        end = Math.Min(end, start + MaxLines - 1);
        var result = new StringBuilder();
        for (var i = start; i <= end; i++)
        {
            result.Append(string.Create(CultureInfo.InvariantCulture, $"{i}: {lines[i - 1]}\n"));
        }

        return result.ToString();
    }

    private static int? Number(JsonElement arguments, string name) =>
        arguments.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n)
            ? n
            : null;
}

/// <summary>Globs of <c>applies_to</c>: <c>**</c> any folders, <c>*</c> within a name, <c>?</c> one character.</summary>
public static class Glob
{
    /// <summary>True when <paramref name="globs"/> is empty (all files) or one glob matches.</summary>
    public static bool Matches(IReadOnlyList<string> globs, string path)
    {
        ArgumentNullException.ThrowIfNull(globs);
        var normalized = CaseInput.Normalize(path);
        return globs.Count == 0 || globs.Any(g => ToRegex(g).IsMatch(normalized));
    }

    private static Regex ToRegex(string glob)
    {
        var pattern = new StringBuilder("^");
        var g = CaseInput.Normalize(glob);
        for (var i = 0; i < g.Length; i++)
        {
            if (g[i] == '*' && i + 1 < g.Length && g[i + 1] == '*')
            {
                var slash = i + 2 < g.Length && g[i + 2] == '/';
                pattern.Append(slash ? "(.*/)?" : ".*");
                i += slash ? 2 : 1;
            }
            else if (g[i] == '*')
            {
                pattern.Append("[^/]*");
            }
            else if (g[i] == '?')
            {
                pattern.Append("[^/]");
            }
            else
            {
                pattern.Append(Regex.Escape(g[i].ToString(CultureInfo.InvariantCulture)));
            }
        }

        return new Regex(pattern.Append('$').ToString(), RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
    }
}
