using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Yade.Core;
using Yade.Core.Review;

namespace Yade.Application;

/// <summary>Result of a reviewer scan: the people who opened review threads in the completed pull requests of the
/// period, alphabetical and without counts.</summary>
public sealed record ReviewerScan(IReadOnlyList<DiscoveryReviewer> Reviewers, int PullRequests, DateTimeOffset From, DateTimeOffset To);

/// <summary>Result of collecting: pull requests and threads read, comments kept and where, and the estimate for reading
/// them with the default model (tokens; USD when the model has a price).</summary>
public sealed record DiscoveryCollect(
    int PullRequests, int Threads, int Kept, int New, string File, int Tokens, string? Model, decimal? Usd, DateTimeOffset From, DateTimeOffset To);

/// <summary>Rule discovery from review comments (change add-rule-discovery, decision 66): scans who wrote review comments,
/// keeps the chosen people in <c>yade.json</c> and collects their comments into a local file for the skill
/// <c>yade-rule-discovery</c>. Deterministic, without a model; comment texts stay on this computer.</summary>
public sealed class DiscoveryService(YadeEnvironment environment)
{
    /// <summary>Folder of the collected comments; else <c>&lt;LocalApplicationData&gt;/yade/discovery</c>.</summary>
    public const string FolderVariable = "YADE_DISCOVERY";

    /// <summary>Default period: the last twelve months.</summary>
    public const int DefaultMonths = 12;

    public const string CommentsFile = "comments.jsonl";

    private const string MarkFile = "last-run.json";

    /// <summary>Camel case; letters of every language stay readable in the file.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    /// <summary>The people chosen for the project, from <c>discovery.reviewers</c> of <c>yade.json</c>.</summary>
    public static IReadOnlyList<DiscoveryReviewer> Chosen(string rulesFolder) =>
        Directory.Exists(rulesFolder) ? RuleConfigFile.Load(rulesFolder).Discovery.Reviewers : [];

    /// <summary>Saves the chosen people in <c>yade.json</c> (not committed; push it with the rule branch).</summary>
    public static void SaveChosen(string rulesFolder, IReadOnlyList<DiscoveryReviewer> reviewers) =>
        RuleConfigFile.WriteDiscoveryReviewers(rulesFolder, reviewers);

    /// <summary>Start of the default period ending at <paramref name="now"/>.</summary>
    public static DateTimeOffset Start(DateTimeOffset now, int months = DefaultMonths) => now.AddMonths(-months);

    /// <summary>Reads the completed pull requests of the period and returns everyone who opened a review thread there.
    /// Keeps nothing.</summary>
    public ReviewerScan Reviewers(Project project, DateTimeOffset from, DateTimeOffset to, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        var read = Read(project, from, to, progress, cancel);
        return new ReviewerScan(ReviewComments.Reviewers(read), read.Count, from, to);
    }

    /// <summary>Collects the review threads the chosen people opened in the completed pull requests of the period into
    /// <c>comments.jsonl</c> of the project's discovery folder. <paramref name="reviewers"/> overrides the list of
    /// <c>yade.json</c> for this run. <paramref name="sinceLast"/> reads only what was closed after the last run and adds
    /// it to the file. Without anyone chosen it stops: there is no "all comments" default.</summary>
    public DiscoveryCollect Collect(
        Project project, DateTimeOffset from, DateTimeOffset to, IReadOnlyList<DiscoveryReviewer>? reviewers, bool sinceLast,
        IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        var chosen = reviewers is { Count: > 0 } ? reviewers : Chosen(project.Rules);
        if (chosen.Count == 0)
        {
            throw new InvalidOperationException(
                "no reviewers chosen: pick them on Train › New rules in the manager, or run yade rules discover reviewers and pass --reviewers");
        }

        var folder = Folder(project);
        var mark = Path.Join(folder, MarkFile);
        if (sinceLast && File.Exists(mark) && JsonSerializer.Deserialize<DiscoveryMark>(File.ReadAllText(mark), Json) is { } last && last.To > from)
        {
            from = last.To;
        }

        var read = Read(project, from, to, progress, cancel);
        var comments = ReviewComments.Collect(read, chosen);
        Directory.CreateDirectory(folder);
        var file = Path.Join(folder, CommentsFile);
        List<DiscoveredComment> kept = sinceLast && File.Exists(file)
            ? File.ReadAllLines(file).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<DiscoveredComment>(l, Json)).OfType<DiscoveredComment>().ToList()
            : [];
        var known = kept.Select(c => (c.PullRequest, c.Thread)).ToHashSet();
        var fresh = comments.Where(c => !known.Contains((c.PullRequest, c.Thread))).ToList();
        var all = kept.Concat(fresh).OrderBy(c => c.PullRequest).ThenBy(c => c.Thread).ToList();
        File.WriteAllLines(file, all.Select(c => JsonSerializer.Serialize(c, Json)));
        File.WriteAllText(mark, JsonSerializer.Serialize(new DiscoveryMark(to), Json));

        var tokens = ReviewComments.Tokens(all);
        var (model, usd) = Estimate(project.Rules, tokens);
        return new DiscoveryCollect(read.Count, read.Sum(p => p.Threads.Count), all.Count, fresh.Count, file, tokens, model, usd, from, to);
    }

    /// <summary>The local folder of the project's collected comments; never in a repository.</summary>
    public string Folder(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var root = environment.Variables(FolderVariable) is { Length: > 0 } configured
            ? configured
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yade", "discovery");
        var name = string.Concat(project.Name.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_'));
        return Path.Join(root, name.Length > 0 ? name : "project");
    }

    private List<PullRequestThreads> Read(Project project, DateTimeOffset from, DateTimeOffset to, IProgress<string>? progress, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(project);
        using var workflow = new ReviewWorkflow(environment, project);
        progress?.Report("reading completed pull requests …");
        var completed = workflow.Completed(from).Where(p => p.Closed <= to).ToList();
        var result = new List<PullRequestThreads>();
        for (var i = 0; i < completed.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            progress?.Report(string.Create(CultureInfo.InvariantCulture, $"pull request {i + 1} of {completed.Count}"));
            var pr = completed[i];
            result.Add(new PullRequestThreads(pr.PullRequest, pr.Closed, workflow.Threads(pr.PullRequest.Id)));
        }

        return result;
    }

    /// <summary>The default model of the rule repository and what reading <paramref name="tokens"/> with it costs: input
    /// plus a quarter of it as answer, at the price of <c>models.json</c>.</summary>
    private (string? Model, decimal? Usd) Estimate(string rulesFolder, int tokens)
    {
        var model = Directory.Exists(rulesFolder) ? RuleConfigFile.Load(rulesFolder).DefaultModel : null;
        if (model is null)
        {
            return (null, null);
        }

        try
        {
            var prices = environment.LoadModelSettings(null).Prices;
            return prices.TryGetValue(model, out var price)
                ? (model, Math.Round((tokens * price.InputPerMillion + tokens / 4m * price.OutputPerMillion) / 1_000_000m, 3))
                : (model, null);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            return (model, null);
        }
    }
}

/// <summary>When the last collection ended, for <c>--since-last</c>.</summary>
internal sealed record DiscoveryMark(DateTimeOffset To);
