using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace Yaar.Spike.Knowledge;

/// <summary>The local folder of one project (design D10). Never inside a git working copy: it holds real code and comments.</summary>
internal sealed class DataFolder
{
    public const string Variable = "YAAR_KNOWLEDGE_SPIKE";

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };
    internal static readonly JsonSerializerOptions Indented = new(Json) { WriteIndented = true };

    public DataFolder(string root)
    {
        Root = Path.GetFullPath(root);
        for (var folder = new DirectoryInfo(Root); folder is not null; folder = folder.Parent)
        {
            if (Path.Exists(Path.Join(folder.FullName, ".git")))
            {
                throw new InvalidOperationException($"{Root} is inside a git working copy; the data of real pull requests must not be there. Set {Variable} to another folder");
            }
        }

        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public static string DefaultRoot(string project, Func<string, string?> variables)
    {
        var root = variables(Variable) is { Length: > 0 } configured
            ? configured
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", "spike-knowledge");
        var name = string.Concat(project.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_')).Trim('.');
        return Path.Join(root, name.Length > 0 ? name : "project");
    }

    public string PathOf(string name) => Path.Join(Root, name);

    public IReadOnlyList<CollectedPullRequest> PullRequests() =>
        [.. Lines<CollectedPullRequest>("pull-requests.jsonl").OrderBy(p => p.Closed).ThenBy(p => p.Id)];

    public void SavePullRequests(IEnumerable<CollectedPullRequest> pullRequests) => Replace("pull-requests.jsonl", pullRequests);

    public IReadOnlyList<CapturedPullRequest> Captured() => Lines<CapturedPullRequest>("captured.jsonl");

    /// <summary>The events of captured pull requests. A run that was stopped between writing the events and the mark "captured" leaves
    /// events of a pull request that is captured again; they do not count.</summary>
    public IReadOnlyList<KnowledgeEvent> Events()
    {
        var done = Captured().Select(c => c.Id).ToHashSet();
        return [.. Lines<KnowledgeEvent>("events.jsonl").Where(e => done.Contains(e.Evidence.PullRequest))];
    }

    public void AddCapture(CapturedPullRequest captured, IReadOnlyList<KnowledgeEvent> events)
    {
        var all = Lines<KnowledgeEvent>("events.jsonl");
        if (all.Any(e => e.Evidence.PullRequest == captured.Id))
        {
            Replace("events.jsonl", all.Where(e => e.Evidence.PullRequest != captured.Id));
        }

        foreach (var line in events)
        {
            Append("events.jsonl", line);
        }

        Append("captured.jsonl", captured);
    }

    public IReadOnlyList<ReplayRun> Replays() => Lines<ReplayRun>("replays.jsonl");

    public void AddReplay(ReplayRun run) => Append("replays.jsonl", run);

    /// <summary>The newest score of every pull request.</summary>
    public IReadOnlyDictionary<int, PullRequestScore> Scores() =>
        Lines<PullRequestScore>("scores.jsonl").GroupBy(s => s.PullRequest).ToDictionary(g => g.Key, g => g.Last());

    public void AddScore(PullRequestScore score) => Append("scores.jsonl", score);

    public IReadOnlyList<ModelCall> Calls() => Lines<ModelCall>("calls.jsonl");

    public void AddCall(ModelCall call) => Append("calls.jsonl", call);

    public void SaveDiff(int pullRequest, string diff)
    {
        Directory.CreateDirectory(PathOf("diffs"));
        File.WriteAllText(DiffFile(pullRequest), diff);
    }

    public string? Diff(int pullRequest) => File.Exists(DiffFile(pullRequest)) ? File.ReadAllText(DiffFile(pullRequest)) : null;

    public T? Load<T>(string name) where T : class =>
        File.Exists(PathOf(name)) ? JsonSerializer.Deserialize<T>(File.ReadAllText(PathOf(name)), Json) : null;

    public void Save<T>(string name, T value) => File.WriteAllText(PathOf(name), JsonSerializer.Serialize(value, Indented));

    private string DiffFile(int pullRequest) => Path.Join(PathOf("diffs"), pullRequest.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".diff");

    private void Append<T>(string name, T value)
    {
        // A line that was cut off when the program was stopped must not swallow the next one.
        var file = PathOf(name);
        var cut = false;
        if (File.Exists(file))
        {
            using var stream = File.OpenRead(file);
            if (stream.Length > 0)
            {
                stream.Seek(-1, SeekOrigin.End);
                cut = stream.ReadByte() != '\n';
            }
        }

        File.AppendAllText(file, (cut ? "\n" : "") + JsonSerializer.Serialize(value, Json) + "\n");
    }

    private void Replace<T>(string name, IEnumerable<T> values)
    {
        var temporary = PathOf(name + ".new");
        File.WriteAllText(temporary, string.Concat(values.Select(v => JsonSerializer.Serialize(v, Json) + "\n")));
        File.Move(temporary, PathOf(name), overwrite: true);
    }

    private List<T> Lines<T>(string name)
    {
        var result = new List<T>();
        if (!File.Exists(PathOf(name)))
        {
            return result;
        }

        foreach (var line in File.ReadLines(PathOf(name)).Where(l => l.Length > 0))
        {
            try
            {
                if (JsonSerializer.Deserialize<T>(line, Json) is { } value)
                {
                    result.Add(value);
                }
            }
            catch (JsonException)
            {
                // The line was cut off when the program was stopped; its step runs again.
            }
        }

        return result;
    }
}
