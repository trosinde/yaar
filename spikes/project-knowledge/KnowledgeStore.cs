using System.Globalization;
using System.Text;

namespace Yaar.Spike.Knowledge;

internal interface IKnowledgeStore
{
    /// <summary>The knowledge from everything that was closed before <paramref name="time"/>; null: all of it.</summary>
    /// <param name="rework">False: only what the comments gave, as if the step "rework" had never run.</param>
    IReadOnlyList<Entry> AsOf(DateTimeOffset? time, bool rework);
}

/// <summary>Builds the knowledge from the event log (design D5). Order is the closing time of the pull requests, not the order of capturing,
/// so an older pull request captured later does not leak into the past.</summary>
internal sealed class KnowledgeStore(IEnumerable<KnowledgeEvent> events) : IKnowledgeStore
{
    private readonly List<KnowledgeEvent> _events = [.. events];

    public IReadOnlyList<Entry> AsOf(DateTimeOffset? time, bool rework)
    {
        var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var e in _events.Where(e => (time is null || e.Evidence.At < time) && (rework || e.Evidence.Change is null)).OrderBy(e => e.Evidence.At))
        {
            if (e is { Kind: "new", Text: { } text })
            {
                entries[e.Entry] = new Entry(e.Entry, text, [e.Evidence], null, []);
            }
            else if (entries.TryGetValue(e.Entry, out var entry))
            {
                entries[e.Entry] = e.Kind switch
                {
                    "confirm" => entry with { Evidence = [.. entry.Evidence, e.Evidence] },
                    "replaced" => entry with { ReplacedBy = e.Other },
                    "contradicted" when e.Other is { } other && !entry.Contradicts.Contains(other) => entry with { Contradicts = [.. entry.Contradicts, other] },
                    _ => entry,
                };
            }
        }

        return [.. entries.Values.OrderBy(e => e.Id, StringComparer.Ordinal)];
    }

    /// <summary>The entries that still hold: not replaced by a newer one.</summary>
    public static IReadOnlyList<Entry> Valid(IReadOnlyList<Entry> entries) => [.. entries.Where(e => e.ReplacedBy is null)];

    /// <summary>One Markdown file per entry; the folder can be deleted at any time and is built again.</summary>
    public static void WriteFiles(IReadOnlyList<Entry> entries, string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Directory.CreateDirectory(folder);
        foreach (var entry in entries)
        {
            File.WriteAllText(Path.Join(folder, entry.Id + ".md"), Markdown(entry));
        }
    }

    /// <summary>The head of an entry, the only part that stands in every prompt.</summary>
    public static string Head(Entry entry) =>
        $"{entry.Id} | {entry.Text.Title} | applies when: {entry.Text.When} | terms: {string.Join(", ", entry.Text.Terms)}"
        + (entry.Contradicts.Count > 0 ? " | contradicts: " + string.Join(", ", entry.Contradicts) : "");

    public static string Markdown(Entry entry)
    {
        var c = CultureInfo.InvariantCulture;
        var text = new StringBuilder("---\n");
        text.Append("id: ").Append(entry.Id).Append("\ntitle: ").Append(Line(entry.Text.Title)).Append("\nwhen: ").Append(Line(entry.Text.When))
            .Append("\nterms: ").Append(Line(string.Join(", ", entry.Text.Terms))).Append("\nstatus: ").Append(entry.ReplacedBy is null ? "draft" : "replaced")
            .Append("\nevidence: ").Append(string.Join(", ", entry.Evidence.Select(e => string.Create(c, $"pull request {e.PullRequest} {(e.Change is null ? string.Create(c, $"thread {e.Thread}") : "rework " + e.Change)} ({e.Component})"))))
            .Append(c, $"\nlast_confirmed: {entry.LastConfirmed:yyyy-MM-dd}");
        if (entry.ReplacedBy is { } by)
        {
            text.Append("\nreplaced_by: ").Append(by);
        }

        if (entry.Contradicts.Count > 0)
        {
            text.Append("\ncontradicts: ").Append(string.Join(", ", entry.Contradicts));
        }

        text.Append("\n---\n\n## Decision\n\n").Append(entry.Text.Decision).Append("\n\n## Why\n\n").Append(entry.Text.Why ?? "Not said in the comment.");
        if (entry.Text.DoesNotApply is { } not)
        {
            text.Append("\n\n## Does not apply\n\n").Append(not);
        }

        if (entry.Text.Added is { } added)
        {
            text.Append("\n\n## Added by the model, not said in the comment\n\n").Append(added);
        }

        return text.Append('\n').ToString();
    }

    private static string Line(string text) => text.ReplaceLineEndings(" ");
}
