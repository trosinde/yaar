using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Cache;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>What goes into a review results file.</summary>
/// <param name="Repository">One code repository of the project; null: all of them.</param>
/// <param name="Since">Only pull requests whose latest review was saved at or after this time; null: all.</param>
/// <param name="PullRequests">Only these pull requests; null: all (change add-review-results-sync).</param>
/// <param name="OwnOnly">Only reviews made on this computer, not imported ones (what a manager shares).</param>
public sealed record ReviewExportOptions(string? Repository = null, DateTimeOffset? Since = null, IReadOnlyCollection<int>? PullRequests = null,
    bool OwnOnly = false);

/// <summary>The latest saved review of a pull request, without its content (the list of the YAAR server).</summary>
public sealed record ReviewSummary(string Repository, int PullRequest, string SourceCommit, DateTimeOffset Saved, bool Imported);

/// <summary>What was exported.</summary>
public sealed record ReviewsExported(string File, int PullRequests, int Reviews);

/// <summary>A pull request of the file compared with this computer.</summary>
public enum ReviewImportState
{
    /// <summary>No review of the pull request here.</summary>
    New,

    /// <summary>Another source commit, saved later than the review here.</summary>
    Newer,

    /// <summary>The same source commit as the review here.</summary>
    Same,

    /// <summary>Another source commit, saved earlier than the review here: only the history gets it.</summary>
    Older,
}

/// <summary>One pull request of the file as the preview shows it.</summary>
/// <param name="Key"><c>&lt;repository key&gt;-pr&lt;id&gt;</c>.</param>
/// <param name="Blocked">Why it cannot be imported; null when it can.</param>
/// <param name="LocalSaved">When the review here was saved; null without one.</param>
public sealed record ReviewImportRow(
    string Key, string Repository, int PullRequest, string Title, string SourceCommit, DateTimeOffset Saved, int Findings,
    int History, ReviewImportState State, string? Blocked, DateTimeOffset? LocalSaved)
{
    public bool CanChoose => Blocked is null && State != ReviewImportState.Same;

    /// <summary>New and newer are ticked at first, same and older not.</summary>
    public bool ChosenAtFirst => Blocked is null && State is ReviewImportState.New or ReviewImportState.Newer;

    /// <summary>"new", "newer", "same", "older" or "not possible".</summary>
    public string StateText => Blocked is not null ? "not possible" : State.ToString().ToLowerInvariant();
}

/// <summary>An opened review results file compared with this computer. Nothing is written yet.</summary>
public sealed class ReviewImportPlan
{
    internal ReviewImportPlan(string file, DateTimeOffset exported, string project, IReadOnlyList<ReviewImportRow> rows,
        IReadOnlyDictionary<string, ImportGroup> groups)
    {
        File = file;
        Exported = exported;
        Project = project;
        Rows = rows;
        Groups = groups;
    }

    public string File { get; }

    public DateTimeOffset Exported { get; }

    /// <summary>Name of the project on the exporting computer, for the user only.</summary>
    public string Project { get; }

    public IReadOnlyList<ReviewImportRow> Rows { get; }

    internal IReadOnlyDictionary<string, ImportGroup> Groups { get; }
}

/// <summary>What an import did.</summary>
public sealed record ReviewsImported(int PullRequests, int Reviews);

/// <summary>The reviews of one pull request of a file, checked; <see cref="LocalUrl"/> is the address of the project here.</summary>
internal sealed record ImportGroup(string LocalUrl, int PullRequest, ReviewResult Latest, DateTimeOffset Saved,
    IReadOnlyList<(ReviewResult Review, DateTimeOffset Saved)> History);

/// <summary>Review results from one computer to another (change add-review-transfer, decision 124): the saved reviews of a
/// project with their history as one file, code quotes included, and the way back with a preview. Not encrypted and without
/// expiry: no key, no token and no setting travels. Never for the rule repository (decision 37). Manager, YAAR Web and
/// command line use this service; an imported review counts like an own one but costs nothing here.</summary>
public sealed class ReviewTransferService
{
    public const string Extension = ".yaar-reviews";
    public const string Format = "yaar-reviews/1";

    /// <summary>Largest file that is read.</summary>
    public const long MaxBytes = 200L * 1024 * 1024;

    /// <summary>Shown wherever a file is exported.</summary>
    public const string Warning = "Contains code quotes and finding texts. Give it only to people with access to the code. Never put it into the rule repository.";

    private const int MaxText = 20_000;

    private static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    private readonly string _reviews;
    private readonly TimeProvider _time;

    /// <summary>The service on one reviews folder: <c>reviews/</c> of the manager and the command line, or of a project of YAAR
    /// Web.</summary>
    public ReviewTransferService(string reviewsFolder, TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reviewsFolder);
        _reviews = reviewsFolder;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>The service on the reviews folder of this user: <paramref name="option"/>, else <c>YAAR_REVIEWS</c>, else the local
    /// application data folder – the folder of the manager and the command line.</summary>
    public static ReviewTransferService ForUser(YaarEnvironment environment, string? option = null, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return new ReviewTransferService(ReviewStore.ResolveFolder(option, environment.Variables), time);
    }

    /// <summary>Keeps an uploaded file in <paramref name="folder"/> until it is imported or cancelled (YAAR Web); files older than a day
    /// are deleted. Returns the token that names it; null when the upload is empty or larger than <see cref="MaxBytes"/>.</summary>
    public static async Task<string?> ReceiveAsync(Stream upload, long length, string folder, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(upload);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        if (length is <= 0 or > MaxBytes)
        {
            return null;
        }

        Directory.CreateDirectory(folder);
        foreach (var old in new DirectoryInfo(folder).EnumerateFiles("*" + Extension).Where(f => f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)))
        {
            old.Delete();
        }

        var token = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        using var target = File.Create(Path.Join(folder, token + Extension));
        await upload.CopyToAsync(target, cancel).ConfigureAwait(false);
        return token;
    }

    /// <summary>The file of an upload token in <paramref name="folder"/>: 32 hex characters, nothing else reaches a path; null
    /// when there is none.</summary>
    public static string? Received(string folder, string? token)
    {
        if (token is not { Length: 32 } || !token.All(char.IsAsciiHexDigitLower))
        {
            return null;
        }

        var file = Path.Join(folder, token + Extension);
        return File.Exists(file) ? file : null;
    }

    /// <summary>"yaar-reviews-shop-2026-12-21.yaar-reviews"; the project name only with letters, digits and hyphens.</summary>
    public string SuggestedName(string project)
    {
        var name = new string((project ?? "").Select(c => char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-').ToArray()).Trim('-');
        return "yaar-reviews-" + (name.Length > 0 ? name + "-" : "") + _time.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + Extension;
    }

    /// <summary>Writes the latest review of every pull request of <paramref name="repositories"/> and its history to
    /// <paramref name="file"/>. Decisions, usage records, gym runs, logs and settings are never read.</summary>
    public ReviewsExported Export(string file, string project, IReadOnlyList<string> repositories, ReviewExportOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        ArgumentNullException.ThrowIfNull(repositories);
        options ??= new ReviewExportOptions();
        var chosen = options.Repository is null ? repositories : repositories.Where(r => SameRepository(r, options.Repository)).ToList();
        if (chosen.Count == 0)
        {
            throw new InvalidOperationException(options.Repository is null
                ? "The project has no code repository."
                : $"{options.Repository} is not a code repository of the project.");
        }

        var entries = new JsonArray();
        var pullRequests = 0;
        foreach (var repository in chosen)
        {
            foreach (var (review, saved) in ReviewStore.Latest(_reviews, repository)
                .Where(r => options.Since is not { } since || r.Saved >= since)
                .Where(r => options.PullRequests is not { } only || only.Contains(r.Review.PullRequest))
                .Where(r => !options.OwnOnly || r.Review.Imported is null)
                .OrderBy(r => r.Review.PullRequest))
            {
                pullRequests++;
                entries.Add(Entry(review, saved, latest: true));
                var history = ReviewStore.HistoryFolderOf(_reviews, repository, review.PullRequest);
                if (!Directory.Exists(history))
                {
                    continue;
                }

                var older = Directory.EnumerateFiles(history, "*.json").Order(StringComparer.Ordinal)
                    .Select(path => (Path: path, Review: Read(path)))
                    .Where(x => x.Review is not null && !x.Review.SourceCommit.Equals(review.SourceCommit, StringComparison.OrdinalIgnoreCase));
                foreach (var (path, old) in older)
                {
                    entries.Add(Entry(old!, File.GetLastWriteTimeUtc(path), latest: false));
                }
            }
        }

        var document = new JsonObject
        {
            ["format"] = Format,
            ["exported"] = _time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture),
            ["version"] = typeof(ReviewTransferService).Assembly.GetName().Version?.ToString() ?? "0.0.0",
            ["project"] = project ?? "",
            ["repositories"] = Repositories(chosen),
            ["reviews"] = entries,
        };
        var folder = Path.GetDirectoryName(Path.GetFullPath(file));
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        File.WriteAllText(file, document.ToJsonString(_indented));
        return new ReviewsExported(file, pullRequests, entries.Count);
    }

    /// <summary>The same file as <see cref="Export"/>, as bytes for a download.</summary>
    public byte[] ExportBytes(string project, IReadOnlyList<string> repositories, ReviewExportOptions? options = null)
    {
        var folder = Path.Join(Path.GetTempPath(), "yaar-reviews-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        var file = Path.Join(folder, "export" + Extension);
        try
        {
            Export(file, project, repositories, options);
            return File.ReadAllBytes(file);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>The latest review of every pull request of <paramref name="repositories"/>, without content.</summary>
    public IReadOnlyList<ReviewSummary> Summary(IReadOnlyList<string> repositories)
    {
        ArgumentNullException.ThrowIfNull(repositories);
        return [.. repositories.SelectMany(repository => ReviewStore.Latest(_reviews, repository)
            .Select(r => new ReviewSummary(repository, r.Review.PullRequest, r.Review.SourceCommit, r.Saved, r.Review.Imported is not null)))
            .OrderBy(r => r.Repository, StringComparer.Ordinal).ThenBy(r => r.PullRequest)];
    }

    /// <summary>Reads a file and compares every pull request with this computer. Writes nothing.</summary>
    /// <param name="repositories">The code repositories of the projects here; reviews of others cannot be imported.</param>
    /// <param name="laterWinsOnSameCommit">The YAAR server: a review of the same commit saved later than the one here is
    /// newer, so the youngest review counts (change add-review-results-sync, design D4a). Off for a manager: it keeps its own.</param>
    public ReviewImportPlan Open(string file, IReadOnlyList<string> repositories, bool laterWinsOnSameCommit = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        ArgumentNullException.ThrowIfNull(repositories);
        var info = new FileInfo(file);
        if (!info.Exists)
        {
            throw new InvalidOperationException($"{file} does not exist.");
        }

        if (info.Length > MaxBytes)
        {
            throw new InvalidOperationException("The file is larger than 200 MB; export fewer pull requests, for example with \"Reviewed since\".");
        }

        JsonObject root;
        try
        {
            root = JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? throw new JsonException("not an object");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("This is not a review results file of YAAR.", ex);
        }

        if (Text(root["format"]) is not Format)
        {
            throw new InvalidOperationException("This is not a review results file of YAAR, or one of a newer version.");
        }

        var exported = DateTimeOffset.TryParse(Text(root["exported"]), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var e)
            ? e : DateTimeOffset.MinValue;
        var project = Text(root["project"]) ?? "";

        var latest = new List<(ReviewResult? Review, DateTimeOffset Saved, string? Problem)>();
        var older = new List<(ReviewResult Review, DateTimeOffset Saved)>();
        foreach (var node in root["reviews"] as JsonArray ?? new JsonArray())
        {
            var (review, saved, problem) = Parse(node);
            if (node is JsonObject entry && entry["latest"] is JsonValue flag && flag.TryGetValue<bool>(out var isLatest) && isLatest)
            {
                latest.Add((review, saved, problem));
            }
            else if (review is not null && problem is null)
            {
                older.Add((review, saved));
            }
        }

        var rows = new List<ReviewImportRow>();
        var groups = new Dictionary<string, ImportGroup>(StringComparer.Ordinal);
        foreach (var (review, saved, problem) in latest)
        {
            if (review is null)
            {
                rows.Add(new ReviewImportRow("invalid-" + rows.Count.ToString(CultureInfo.InvariantCulture), "", 0, "", "", saved, 0, 0,
                    ReviewImportState.New, problem ?? "The review cannot be read.", null));
                continue;
            }

            var local = repositories.FirstOrDefault(r => SameRepository(r, review.RepositoryUrl ?? ""));
            var key = KeyOf(review.RepositoryUrl, review.PullRequest);
            if (groups.ContainsKey(key) || rows.Any(r => r.Key == key))
            {
                continue; // the same pull request twice: the first one counts
            }

            var history = older.Where(o => SameRepository(o.Review.RepositoryUrl, review.RepositoryUrl ?? "") && o.Review.PullRequest == review.PullRequest).ToList();
            var blocked = problem ?? (local is null ? "repository not in a project here" : null);
            ReviewResult? here = null;
            DateTimeOffset? localSaved = null;
            if (local is not null && File.Exists(ReviewStore.PathOf(_reviews, local, review.PullRequest)))
            {
                var path = ReviewStore.PathOf(_reviews, local, review.PullRequest);
                here = Read(path);
                localSaved = File.GetLastWriteTimeUtc(path);
            }

            var state = here is null ? ReviewImportState.New
                : here.SourceCommit.Equals(review.SourceCommit, StringComparison.OrdinalIgnoreCase)
                    ? laterWinsOnSameCommit && saved > localSaved ? ReviewImportState.Newer : ReviewImportState.Same
                : saved > localSaved ? ReviewImportState.Newer
                : ReviewImportState.Older;
            rows.Add(new ReviewImportRow(key, review.RepositoryUrl ?? "", review.PullRequest, review.Title ?? "", review.SourceCommit ?? "", saved,
                problem is null ? review.Findings.Count : 0, history.Count, state, blocked, localSaved));
            if (blocked is null)
            {
                groups[key] = new ImportGroup(local!, review.PullRequest, review, saved, history);
            }
        }

        return new ReviewImportPlan(file, exported, project, rows, groups);
    }

    /// <summary>Writes the chosen pull requests, all or none: new and newer as the latest review with their history, older ones
    /// into the history only. Imported reviews are marked and keep the time they were saved; nothing goes to the usage
    /// outbox.</summary>
    /// <param name="chosen">Keys of the rows to import (<see cref="ReviewImportRow.Key"/>).</param>
    public ReviewsImported Import(ReviewImportPlan plan, IReadOnlyCollection<string> chosen, Action<string>? step = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(chosen);
        var now = _time.GetUtcNow();
        var mark = new ReviewImport(plan.Exported, now);
        var writes = new List<(string File, string Json, DateTimeOffset Saved)>();
        var imported = new List<ImportGroup>();
        foreach (var row in plan.Rows.Where(r => r.CanChoose && chosen.Contains(r.Key)))
        {
            if (!plan.Groups.TryGetValue(row.Key, out var group))
            {
                continue;
            }

            imported.Add(group);
            step?.Invoke(string.Create(CultureInfo.InvariantCulture, $"pull request {group.PullRequest} …"));
            var all = group.History.Append((group.Latest, group.Saved));
            foreach (var (review, saved) in all)
            {
                if (ReviewStore.HistoryFileOf(_reviews, group.LocalUrl, group.PullRequest, review.SourceCommit) is { } history && !File.Exists(history))
                {
                    writes.Add((history, ReviewStore.ToJson(Local(review, group.LocalUrl, mark)), saved));
                }
            }

            if (row.State != ReviewImportState.Older)
            {
                writes.Add((ReviewStore.PathOf(_reviews, group.LocalUrl, group.PullRequest), ReviewStore.ToJson(Local(group.Latest, group.LocalUrl, mark)), group.Saved));
            }
        }

        var before = writes.Select(w => w.File).Distinct(StringComparer.Ordinal)
            .ToDictionary(f => f, f => File.Exists(f) ? (File.ReadAllBytes(f), File.GetLastWriteTimeUtc(f)) : ((byte[], DateTime)?)null, StringComparer.Ordinal);
        try
        {
            foreach (var (path, json, saved) in writes)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                SharedFile.WriteText(path, json);
                File.SetLastWriteTimeUtc(path, saved.UtcDateTime);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            foreach (var (path, old) in before)
            {
                try
                {
                    if (old is { } content)
                    {
                        File.WriteAllBytes(path, content.Item1);
                        File.SetLastWriteTimeUtc(path, content.Item2);
                    }
                    else if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch (Exception undo) when (undo is IOException or UnauthorizedAccessException)
                {
                    // Best effort: the error below names the import as failed.
                }
            }

            throw new InvalidOperationException("The import failed and was undone: " + ex.Message, ex);
        }

        foreach (var group in imported)
        {
            ReviewStore.TrimHistory(_reviews, group.LocalUrl, group.PullRequest);
        }

        return new ReviewsImported(imported.Count, writes.Count);
    }

    /// <summary>Same repository when both name the same cache key (host and path, case and <c>.git</c> ignored).</summary>
    public static bool SameRepository(string a, string b) =>
        Uri.TryCreate(a, UriKind.Absolute, out var x) && Uri.TryCreate(b, UriKind.Absolute, out var y) && CacheLayout.Key(x) == CacheLayout.Key(y);

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static JsonArray Repositories(IEnumerable<string> repositories)
    {
        var array = new JsonArray();
        foreach (var repository in repositories)
        {
            array.Add(JsonValue.Create(repository));
        }

        return array;
    }

    private static string KeyOf(string? repository, int pullRequest) =>
        (Uri.TryCreate(repository, UriKind.Absolute, out var uri) ? CacheLayout.Key(uri) : "unknown")
        + "-pr" + pullRequest.ToString(CultureInfo.InvariantCulture);

    private static ReviewResult Local(ReviewResult review, string localUrl, ReviewImport mark) =>
        review with { RepositoryUrl = localUrl, Imported = review.Imported is { } earlier ? earlier with { Imported = mark.Imported } : mark };

    private static JsonObject Entry(ReviewResult review, DateTimeOffset saved, bool latest) => new()
    {
        ["saved"] = saved.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        ["latest"] = latest,
        ["review"] = JsonNode.Parse(ReviewStore.ToJson(review)),
    };

    private static ReviewResult? Read(string file)
    {
        try
        {
            return ReviewStore.FromJson(SharedFile.ReadText(file));
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>One entry of a file, held to what a saved review may hold; the problem is shown in the preview.</summary>
    private static (ReviewResult? Review, DateTimeOffset Saved, string? Problem) Parse(JsonNode? node)
    {
        var saved = DateTimeOffset.MinValue;
        try
        {
            if (node is not JsonObject entry || entry["review"] is not JsonObject json)
            {
                return (null, saved, "The review cannot be read.");
            }

            if (!DateTimeOffset.TryParse(Text(entry["saved"]), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out saved))
            {
                return (null, DateTimeOffset.MinValue, "The review has no time.");
            }

            var review = ReviewStore.FromJson(json.ToJsonString());
            return (review, saved, Check(review));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or NotSupportedException)
        {
            return (null, saved, "The review cannot be read.");
        }
    }

    /// <summary>Why a review of a file cannot be imported; null when it can.</summary>
    internal static string? Check(ReviewResult review)
    {
        if (review.RepositoryUrl is null || !Uri.TryCreate(review.RepositoryUrl, UriKind.Absolute, out _))
        {
            return "no valid repository address";
        }

        if (review.PullRequest <= 0)
        {
            return "no valid pull request number";
        }

        if (!IsCommit(review.SourceCommit) || !(string.IsNullOrEmpty(review.BaseCommit) || IsCommit(review.BaseCommit)))
        {
            return "no valid commit";
        }

        if (review.Findings is null || review.Rules is null || review.Skipped is null || review.Errors is null)
        {
            return "the review is incomplete";
        }

        if ((review.Title?.Length ?? 0) > 1_000 || review.Findings.Count > 10_000)
        {
            return "the review is too large";
        }

        foreach (var finding in review.Findings)
        {
            if (finding is null || finding.RuleId is null || finding.Message is null)
            {
                return "a finding is incomplete";
            }

            if (finding.File is { } path && (path.Length > 1_000 || Path.IsPathRooted(path) || path.StartsWith('/') || path.StartsWith('\\')
                || path.Split('/', '\\').Any(part => part == "..")))
            {
                return "a finding names a file outside the repository";
            }

            if (finding.Line is < 1 || finding.Message.Length > MaxText || (finding.Code?.Length ?? 0) > MaxText || (finding.Fix?.Length ?? 0) > MaxText)
            {
                return "a finding is too large or has no valid line";
            }
        }

        if (review.Groups is { } groups && (groups.Count > review.Findings.Count
            || groups.Any(g => g is null || g.Members is null || g.Members.Count > review.Findings.Count || (g.Cause?.Length ?? 0) > MaxText)))
        {
            return "the groups of the findings are not valid";
        }

        return null;
    }

    private static bool IsCommit(string? commit) => commit is { Length: >= 7 and <= 64 } && commit.All(char.IsAsciiHexDigit);
}
