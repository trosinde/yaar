using System.Globalization;
using System.Text;
using Yaar.Core.Cache;

namespace Yaar.Core.Gym;

/// <summary>The change of a pull request as the model gets it: <c>git diff</c>, and for every PNG with a draw.io diagram the change of
/// the diagram as text behind it, where git only says that binary files differ (change add-drawio-review). Review and gym use the
/// same, so a measurement says what a review will do. Each diagram is read once.</summary>
public sealed class ChangeDiff(GitRunner git, string repository, string baseCommit, string head)
{
    private readonly CommitFiles _before = new(git, repository, baseCommit);
    private readonly CommitFiles _after = new(git, repository, head);
    private readonly Dictionary<string, string> _diagrams = new(StringComparer.Ordinal);

    /// <summary>The diff of <paramref name="files"/>; empty without files.</summary>
    public string Of(IReadOnlyList<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
        {
            return "";
        }

        var diff = git.Check(repository, ["diff", "--no-color", "--no-renames", "--unified=3", baseCommit, head, "--", .. files]);
        var diagrams = string.Concat(files.Where(DrawioPng.IsPicture).Select(Diagram));
        return diagrams.Length == 0 ? diff : diff + "\n" + diagrams;
    }

    private string Diagram(string file)
    {
        if (!_diagrams.TryGetValue(file, out var text))
        {
            _diagrams[file] = text = Text(file, _before.Diagram(file), _after.Diagram(file));
        }

        return text;
    }

    /// <summary>One hunk with the whole diagram, unchanged lines included: what is connected with a changed box matters. Empty when
    /// both sides have no diagram or say the same.</summary>
    internal static string Text(string file, string? before, string? after)
    {
        if (before == after)
        {
            return "";
        }

        var (old, now) = (Lines(before), Lines(after));
        var text = new StringBuilder()
            .Append(before is null ? "--- /dev/null\n" : "--- a/" + file + "\n")
            .Append(after is null ? "+++ /dev/null\n" : "+++ b/" + file + "\n")
            .Append(string.Create(CultureInfo.InvariantCulture, $"@@ -{(old.Length == 0 ? 0 : 1)},{old.Length} +{(now.Length == 0 ? 0 : 1)},{now.Length} @@\n"));

        // Longest common lines; a diagram has at most DrawioPng.MaxLines + 1 lines.
        var common = new int[old.Length + 1, now.Length + 1];
        for (var i = old.Length - 1; i >= 0; i--)
        {
            for (var j = now.Length - 1; j >= 0; j--)
            {
                common[i, j] = old[i] == now[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        var (a, b) = (0, 0);
        while (a < old.Length || b < now.Length)
        {
            if (a < old.Length && b < now.Length && old[a] == now[b])
            {
                text.Append(' ').Append(old[a]).Append('\n');
                a++;
                b++;
            }
            else if (a < old.Length && (b == now.Length || common[a + 1, b] >= common[a, b + 1]))
            {
                text.Append('-').Append(old[a++]).Append('\n');
            }
            else
            {
                text.Append('+').Append(now[b++]).Append('\n');
            }
        }

        return text.ToString();
    }

    private static string[] Lines(string? text) => text is null ? [] : text.TrimEnd('\n').Split('\n');
}
