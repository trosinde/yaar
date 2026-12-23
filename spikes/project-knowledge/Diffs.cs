using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Yaar.Spike.Knowledge;

/// <summary>A line of a diff: ' ' unchanged, '+' new, '-' removed, '@' start of a hunk.</summary>
internal sealed record DiffLine(char Kind, int Old, int New, string Text);

internal sealed record DiffFile(string Path, IReadOnlyList<DiffLine> Lines);

/// <summary>Reads unified diffs, for the prompt (with line numbers) and for the review view.</summary>
internal static partial class Diffs
{
    public static IReadOnlyList<DiffFile> Parse(string diff)
    {
        var files = new List<DiffFile>();
        List<DiffLine>? lines = null;
        string? before = null;
        int old = 0, now = 0, oldLeft = 0, newLeft = 0;
        foreach (var raw in diff.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            if (lines is not null && (oldLeft > 0 || newLeft > 0) && (raw.Length == 0 || raw[0] is ' ' or '+' or '-'))
            {
                var kind = raw.Length == 0 ? ' ' : raw[0];
                var text = raw.Length == 0 ? "" : raw[1..];
                lines.Add(new DiffLine(kind, kind == '+' ? 0 : old, kind == '-' ? 0 : now, text));
                if (kind != '+')
                {
                    old++;
                    oldLeft--;
                }

                if (kind != '-')
                {
                    now++;
                    newLeft--;
                }
            }
            else if (raw.StartsWith("--- ", StringComparison.Ordinal))
            {
                before = Name(raw[4..]);
            }
            else if (raw.StartsWith("+++ ", StringComparison.Ordinal))
            {
                lines = [];
                files.Add(new DiffFile(Name(raw[4..]) ?? before ?? "?", lines));
            }
            else if (lines is not null && Hunk().Match(raw) is { Success: true } hunk)
            {
                (old, oldLeft, now, newLeft) = (Number(hunk, 1, 0), Number(hunk, 2, 1), Number(hunk, 3, 0), Number(hunk, 4, 1));
                lines.Add(new DiffLine('@', old, now, raw));
            }
        }

        return files;
    }

    /// <summary>The hunks of a file, each with its head line first.</summary>
    public static IReadOnlyList<IReadOnlyList<DiffLine>> Hunks(DiffFile file)
    {
        var hunks = new List<List<DiffLine>>();
        foreach (var line in file.Lines)
        {
            if (line.Kind == '@')
            {
                hunks.Add([]);
            }

            hunks[^1].Add(line);
        }

        return hunks;
    }

    /// <summary>First and last changed line of a hunk, as line numbers of the old file; an added line counts at the place it was put in.</summary>
    public static (int First, int Last) Changed(IReadOnlyList<DiffLine> hunk)
    {
        var (first, last, next) = (0, 0, Math.Max(1, hunk[0].Old));
        foreach (var line in hunk.Skip(1))
        {
            if (line.Kind != ' ')
            {
                var at = line.Kind == '-' ? line.Old : next;
                first = first == 0 ? at : first;
                last = Math.Max(last, at);
            }

            next = line.Kind == '+' ? next : line.Old + 1;
        }

        return (first, last);
    }

    /// <summary>The diff for the model: every line with its number in the new file, so a finding can name it.</summary>
    public static string Numbered(string diff)
    {
        var text = new StringBuilder();
        foreach (var file in Parse(diff))
        {
            text.Append("=== ").Append(file.Path).Append('\n');
            foreach (var line in file.Lines)
            {
                text.Append(line.Kind == '@' ? "..." : string.Create(CultureInfo.InvariantCulture, $"{(line.Kind == '-' ? "" : line.New),5} {line.Kind} {line.Text}")).Append('\n');
            }
        }

        return text.ToString();
    }

    /// <summary>One hunk for the model, with the numbers of the new file.</summary>
    public static string Numbered(IReadOnlyList<DiffLine> hunk) => string.Concat(hunk.Where(l => l.Kind != '@')
        .Select(line => string.Create(CultureInfo.InvariantCulture, $"{(line.Kind == '-' ? "" : line.New),5} {line.Kind} {line.Text}\n")));

    /// <summary>The hunks of a file's diff that touch the lines <paramref name="from"/> to <paramref name="to"/> of the old file.</summary>
    public static string Touching(string diff, int from, int to, int maxLines = 200)
    {
        var text = new StringBuilder();
        var count = 0;
        var inside = false;
        foreach (var line in Parse(diff).SelectMany(f => f.Lines))
        {
            if (line.Kind == '@')
            {
                var hunk = Hunk().Match(line.Text);
                var (start, length) = (Number(hunk, 1, 0), Number(hunk, 2, 1));
                // Lines that are only added stand behind line "start".
                inside = start <= to && start + Math.Max(length, 1) - 1 >= from;
            }

            if (inside && count++ < maxLines)
            {
                text.Append(line.Kind == '@' ? line.Text : line.Kind + line.Text).Append('\n');
            }
        }

        return count > maxLines ? text.Append("... (cut)\n").ToString() : text.ToString();
    }

    private static string? Name(string path)
    {
        var name = path.TrimEnd('\t', '\r').Trim('"');
        return name == "/dev/null" ? null : name.Length > 2 && name[1] == '/' ? name[2..] : name;
    }

    private static int Number(Match match, int group, int otherwise) =>
        match.Groups[group].Success ? int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture) : otherwise;

    [GeneratedRegex(@"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@")]
    private static partial Regex Hunk();
}
