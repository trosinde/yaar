using System.Globalization;
using Yade.Core.Cache;

namespace Yade.Core.Stats;

/// <summary>When each rule file first appeared on a branch and when it was first <c>released</c>. Two git commands for the
/// whole rules folder instead of two per rule: with many rules the costs page took minutes on Windows, where starting a
/// process is slow (owner test 19.12.2026).</summary>
public static class RuleHistory
{
    private const char DateMark = '@';

    /// <summary>Path below <paramref name="root"/> (forward slashes) → first commit of the file and first commit with
    /// <c>status: released</c>, both as author dates.</summary>
    public static IReadOnlyDictionary<string, (DateTimeOffset? Created, DateTimeOffset? Released)> Read(GitRunner git, string root, string reference)
    {
        ArgumentNullException.ThrowIfNull(git);
        var created = First(git, root, reference, "--diff-filter=A");
        var released = First(git, root, reference, "-G", "^status: *released");
        return created.Keys.Union(released.Keys, StringComparer.Ordinal).ToDictionary(
            path => path,
            path => (created.TryGetValue(path, out var c) ? c : (DateTimeOffset?)null, released.TryGetValue(path, out var r) ? r : (DateTimeOffset?)null),
            StringComparer.Ordinal);
    }

    /// <summary>The oldest commit per file that <paramref name="filter"/> selects. Git lists the newest first, so the last
    /// one of a file wins. Without rename detection a moved file counts as new, as with one command per file.</summary>
    private static Dictionary<string, DateTimeOffset> First(GitRunner git, string root, string reference, params string[] filter)
    {
        var found = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        var log = git.Run(root,
            ["-c", "core.quotepath=off", "log", reference, "--no-renames", "--relative", "--name-only", "--format=" + DateMark + "%aI", .. filter, "--", RuleLoader.RulesFolder]);
        if (!log.Succeeded)
        {
            return found;
        }

        DateTimeOffset? date = null;
        foreach (var line in log.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line[0] == DateMark)
            {
                date = DateTimeOffset.TryParse(line.AsSpan(1), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;
            }
            else if (date is { } at)
            {
                found[line] = at;
            }
        }

        return found;
    }
}
