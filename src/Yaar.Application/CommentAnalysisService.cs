using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Text.Unicode;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>What the analysis made of a group of review comments.</summary>
public enum CandidateKind
{
    /// <summary>Above the thresholds of <c>discovery</c> and covered by no rule: a new rule, preselected.</summary>
    New,

    /// <summary>An existing rule already checks it: its comments become cases of that rule.</summary>
    Covered,

    /// <summary>Below the thresholds: shown folded as single comments.</summary>
    Rare,
}

/// <summary>A rule candidate: comments that name the same problem (change add-comment-analysis). It names nobody; the
/// comments are indexes into the local <c>comments.jsonl</c>.</summary>
/// <param name="Key">Short key for choosing it, <c>c1</c>, <c>c2</c>, …</param>
/// <param name="CoveredBy">Id of the rule that already checks it; null for a new problem.</param>
/// <param name="PullRequests">Distinct pull requests of its comments.</param>
/// <param name="Fixed">Comments whose thread was fixed or closed.</param>
/// <param name="BetterTool">What finds the problem exactly and without a model, e.g. <c>an analyzer</c> (change
/// sharpen-rule-writing); null when a rule fits, and in analyses kept from before.</param>
public sealed record CommentCandidate(
    string Key, string Title, string Problem, string Category, string Level, string? CoveredBy, IReadOnlyList<int> Comments,
    int PullRequests, int Fixed, CandidateKind Kind, string? BetterTool = null)
{
    /// <summary>The problem, and what fits better than a rule; the person decides.</summary>
    [JsonIgnore]
    public string Explanation => BetterTool is null ? Problem : Problem + " Better checked by " + BetterTool + " than by a rule.";

    /// <summary>Ticked when the list opens: a new problem that needs judgement.</summary>
    [JsonIgnore]
    public bool Suggested => Kind == CandidateKind.New && BetterTool is null;
}

/// <summary>Result of an analysis, kept as <c>candidates.json</c> next to the comments until the next analysis.</summary>
/// <param name="Problems">Comments the model read as a problem (questions, praise and noise are left out).</param>
/// <param name="Skipped">Candidates left out because they were skipped before.</param>
/// <param name="CostUsd">Cost of the priced calls; null when no call had a price.</param>
/// <param name="Unpriced">Calls of a model without a price.</param>
public sealed record CommentAnalysis(
    DateTimeOffset Time, string Model, int Comments, int Problems, IReadOnlyList<CommentCandidate> Candidates, int Skipped,
    int Calls, long InputTokens, long OutputTokens, decimal? CostUsd, int Unpriced = 0)
{
    public IEnumerable<CommentCandidate> Of(CandidateKind kind) => Candidates.Where(c => c.Kind == kind);
}

/// <summary>What reading the collected comments will cost, before the first call.</summary>
public sealed record AnalysisEstimate(int Comments, int Tokens, string? Model, CostEstimate Cost);

/// <summary>A draft rule written from a candidate, with its synthetic bad and good case.</summary>
public sealed record CreatedDraft(string Candidate, string RuleId, string RuleFile, string Title);

/// <summary>What "Create drafts" did: the drafts, and the candidates that did not become one, with the reason.</summary>
public sealed record DraftsResult(IReadOnlyList<CreatedDraft> Drafts, IReadOnlyList<string> Problems, decimal? CostUsd);

/// <summary>What "Add as cases" did: the cases, and the candidates that did not become one, with the reason.</summary>
public sealed record CasesResult(IReadOnlyList<AddedCase> Cases, IReadOnlyList<string> Problems, decimal? CostUsd);

/// <summary>Finds rule candidates in the collected review comments with the project's own model access, without OpenCode
/// (change add-comment-analysis, decision 118): reads the comments in packages, groups equal problems, checks them against
/// the rules, writes English draft rules with synthetic cases. Comment texts go to the model (decision 117) and stay in
/// the local discovery folder; nothing names a person (decision 66); nothing reaches the rule repository without a push.</summary>
public sealed partial class CommentAnalysisService(YaarEnvironment environment)
{
    /// <summary>Comments per model call.</summary>
    public const int PackageSize = 50;

    public const string CandidatesFile = "candidates.json";

    /// <summary>Skipped candidates, one line each, in the rule repository: the team shares what it does not want.</summary>
    public const string SkippedFile = "evaluation/discovery.md";

    /// <summary>Answer tokens per comment, for the estimate.</summary>
    private const int AnswerTokensPerComment = 60;

    private const string SkippedHeader =
        "# Skipped rule candidates\n\nWritten by YAAR rule discovery. A later analysis leaves out candidates with the same title.\n\n";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower) },
    };

    private static readonly JsonSerializerOptions Lines = new(JsonSerializerDefaults.Web);

    private readonly YaarEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>The comments collected for <paramref name="project"/>; empty before the first collection.</summary>
    public IReadOnlyList<DiscoveredComment> Comments(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var file = Path.Join(new DiscoveryService(_environment).Folder(project), DiscoveryService.CommentsFile);
        return File.Exists(file)
            ? [.. File.ReadAllLines(file).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<DiscoveredComment>(l, Lines)).OfType<DiscoveredComment>()]
            : [];
    }

    /// <summary>The calls and the cost of reading the collected comments with the default model of the rule repository:
    /// one call per <see cref="PackageSize"/> comments plus one per category to group them.</summary>
    public AnalysisEstimate Estimate(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var comments = Comments(project);
        var rules = RuleLoader.Load(project.Rules);
        var packages = (comments.Count + PackageSize - 1) / PackageSize;
        var groups = comments.Count == 0 ? 0 : Math.Max(1, rules.Rules.Select(r => r.Category).Distinct(StringComparer.Ordinal).Count());
        var calls = packages + groups;
        var index = RuleIndex(rules.Rules).Length / 4;
        var tokens = ReviewComments.Tokens(comments);
        var input = tokens + (long)index * packages + tokens / 2;
        var output = (long)comments.Count * AnswerTokensPerComment;
        var model = rules.Config.DefaultModel;
        ModelPrice? price = null;
        try
        {
            price = model is null ? null : _environment.LoadModelSettings(null).Prices.GetValueOrDefault(model);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or JsonException)
        {
            price = null;
        }

        var cost = calls == 0
            ? new CostEstimate(0, null, 0)
            : price is null
                ? new CostEstimate(calls, null, 0, calls)
                : new CostEstimate(calls, Math.Round(price.Cost(input, output), 3), 0);
        return new AnalysisEstimate(comments.Count, tokens, model, cost);
    }

    /// <summary>The last analysis of <paramref name="project"/>, or null.</summary>
    public CommentAnalysis? Load(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var file = Path.Join(new DiscoveryService(_environment).Folder(project), CandidatesFile);
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<CommentAnalysis>(File.ReadAllText(file), Json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Reads the collected comments with the default model, groups equal problems and checks them against the rules;
    /// keeps the result as <c>candidates.json</c>. Candidates skipped before are left out.</summary>
    public CommentAnalysis Analyze(Project project, DateTimeOffset now, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        var comments = Comments(project);
        if (comments.Count == 0)
        {
            throw new InvalidOperationException("no review comments collected yet: choose people and collect their comments first");
        }

        var rules = RuleLoader.Load(project.Rules);
        var model = rules.Config.DefaultModel
            ?? throw new InvalidOperationException($"{YaarConfig.FileName} has no defaultModel; set it under Settings › Models or with yaar models default");
        using var access = _environment.OpenModels(null);
        var info = access.Catalog().Require(model);
        var gateway = access.Gateway();
        var usage = new Usage();

        // 1. Read: one English problem sentence, category, level and covering rule per comment.
        var read = new Dictionary<int, ReadComment>();
        var index = RuleIndex(rules.Rules);
        var levels = string.Join(", ", rules.Config.Levels.Select(l => l.Id + " " + l.Label));
        var packages = (comments.Count + PackageSize - 1) / PackageSize;
        for (var p = 0; p < packages; p++)
        {
            cancel.ThrowIfCancellationRequested();
            progress?.Report(string.Create(CultureInfo.InvariantCulture, $"reading comments: package {p + 1} of {packages}"));
            var user = new StringBuilder("Rules that exist:\n").Append(index.Length == 0 ? "(none)\n" : index).Append("\nReview comments:\n");
            for (var i = p * PackageSize; i < Math.Min(comments.Count, (p + 1) * PackageSize); i++)
            {
                user.Append('[').Append(i.ToString(CultureInfo.InvariantCulture)).Append("] ").Append(Describe(comments[i])).Append('\n');
            }

            var answer = Run(gateway, info, ReadPrompt(levels), user.ToString(), usage, cancel);
            foreach (var item in Items(answer, "comments"))
            {
                if (Int(item, "index") is { } i && i >= p * PackageSize && i < comments.Count && i < (p + 1) * PackageSize
                    && Text(item, "kind").Equals("problem", StringComparison.OrdinalIgnoreCase) && Text(item, "problem") is { Length: > 0 } problem)
                {
                    var rule = Text(item, "rule");
                    read[i] = new ReadComment(
                        OneLine(problem), Category(Text(item, "category")), Level(Text(item, "level"), rules.Config),
                        rules.Rules.Any(r => r.Id == rule) ? rule : null);
                }
            }
        }

        // 2. Group equal problems per category.
        var groups = new List<(string Title, string Problem, string Category, List<int> Comments, string? BetterTool)>();
        var categories = read.GroupBy(r => r.Value.Category, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        for (var c = 0; c < categories.Count; c++)
        {
            cancel.ThrowIfCancellationRequested();
            var category = categories[c];
            progress?.Report(string.Create(CultureInfo.InvariantCulture, $"grouping problems: {category.Key} ({c + 1} of {categories.Count})"));
            var user = new StringBuilder("Category: ").Append(category.Key).Append("\nProblems:\n");
            foreach (var (i, comment) in category.OrderBy(r => r.Key))
            {
                user.Append('[').Append(i.ToString(CultureInfo.InvariantCulture)).Append("] ").Append(comment.Problem).Append('\n');
            }

            var answer = Run(gateway, info, GroupPrompt, user.ToString(), usage, cancel);
            var left = category.Select(r => r.Key).ToHashSet();
            foreach (var item in Items(answer, "candidates"))
            {
                var members = Ints(item, "comments").Where(left.Remove).ToList();
                if (members.Count > 0)
                {
                    var title = OneLine(Text(item, "title"));
                    groups.Add((title.Length > 0 ? title : read[members[0]].Problem, OneLine(Text(item, "problem")), category.Key, members, BetterTool(Text(item, "tool"))));
                }
            }

            // A problem the model forgot stays a candidate of its own.
            foreach (var i in left.Order())
            {
                groups.Add((read[i].Problem, read[i].Problem, category.Key, [i], null));
            }
        }

        // 3. Check against the rules and the thresholds; leave out what was skipped before.
        var skipped = SkippedTitles(project.Rules);
        var settings = rules.Config.Discovery;
        var candidates = new List<CommentCandidate>();
        var left0 = 0;
        foreach (var (title, problem, category, members, betterTool) in groups)
        {
            if (skipped.Contains(Normalize(title)))
            {
                left0++;
                continue;
            }

            var covered = members.Select(i => read[i].Rule).OfType<string>().GroupBy(r => r, StringComparer.Ordinal)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault();
            var coveredBy = covered is not null && covered.Count() * 2 >= members.Count ? covered.Key : null;
            var pullRequests = members.Select(i => comments[i].PullRequest).Distinct().Count();
            var fixedCount = members.Count(i => comments[i].Status is "fixed" or "closed");
            var level = members.Select(i => read[i].Level).GroupBy(l => l, StringComparer.Ordinal)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
            var kind = coveredBy is not null ? CandidateKind.Covered
                : members.Count >= settings.MinComments && pullRequests >= settings.MinPullRequests ? CandidateKind.New
                : CandidateKind.Rare;
            candidates.Add(new CommentCandidate("", title, problem.Length > 0 ? problem : read[members[0]].Problem, category, level, coveredBy,
                [.. members.Order()], pullRequests, fixedCount, kind, betterTool));
        }

        var ordered = candidates
            .OrderBy(c => c.Kind)
            .ThenByDescending(c => c.Comments.Count)
            .ThenByDescending(c => c.PullRequests)
            .ThenBy(c => c.Title, StringComparer.Ordinal)
            .Select((c, i) => c with { Key = "c" + (i + 1).ToString(CultureInfo.InvariantCulture) })
            .ToList();
        var analysis = new CommentAnalysis(now, info.Id, comments.Count, read.Count, ordered, left0, usage.Calls, usage.Input, usage.Output,
            usage.Cost, usage.Unpriced);
        Save(project, analysis);
        return analysis;
    }

    /// <summary>Writes one English draft rule per chosen candidate (status <c>draft</c>, front matter and sections of the rule
    /// format) with one synthetic bad and one synthetic good case, so the gym can measure it at once. The candidates leave
    /// <c>candidates.json</c>. A draft that does not load is removed again and reported.</summary>
    public DraftsResult CreateDrafts(Project project, IReadOnlyList<string> keys, DateOnly today, IProgress<string>? progress = null,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(keys);
        var analysis = Load(project) ?? throw new InvalidOperationException("no analysis yet: find candidates first");
        var chosen = Choose(analysis, keys);
        var comments = Comments(project);
        var rules = RuleLoader.Load(project.Rules);
        using var access = _environment.OpenModels(null);
        var info = access.Catalog().Require(analysis.Model);
        var gateway = access.Gateway();
        var usage = new Usage();
        var drafts = new List<CreatedDraft>();
        var problems = new List<string>();
        var done = new List<string>();
        foreach (var candidate in chosen)
        {
            cancel.ThrowIfCancellationRequested();
            if (candidate.CoveredBy is { } rule)
            {
                problems.Add($"{candidate.Key} {candidate.Title}: {rule} already checks it; add the comments as cases of {rule}");
                continue;
            }

            progress?.Report($"writing a draft rule: {candidate.Title}");
            try
            {
                var answer = Run(gateway, info, DraftPrompt(rules.Config), DraftInput(candidate, comments), usage, cancel);
                var draft = WriteDraft(project.Rules, candidate, answer, today);
                drafts.Add(draft);
                done.Add(candidate.Key);
            }
            catch (InvalidOperationException ex)
            {
                problems.Add($"{candidate.Key} {candidate.Title}: {ex.Message}");
            }
        }

        Remove(project, analysis, done);
        return new DraftsResult(drafts, problems, usage.Cost);
    }

    /// <summary>Adds one synthetic bad case per chosen covered candidate to the rule that checks it; no new rule. The
    /// candidates leave <c>candidates.json</c>.</summary>
    public CasesResult AddAsCases(Project project, IReadOnlyList<string> keys, DateOnly today, IProgress<string>? progress = null,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(keys);
        var analysis = Load(project) ?? throw new InvalidOperationException("no analysis yet: find candidates first");
        var chosen = Choose(analysis, keys);
        var comments = Comments(project);
        var rules = RuleLoader.Load(project.Rules);
        using var access = _environment.OpenModels(null);
        var info = access.Catalog().Require(analysis.Model);
        var gateway = access.Gateway();
        var usage = new Usage();
        var cases = new List<AddedCase>();
        var problems = new List<string>();
        var done = new List<string>();
        foreach (var candidate in chosen)
        {
            cancel.ThrowIfCancellationRequested();
            if (candidate.CoveredBy is not { } ruleId || rules.Rules.FirstOrDefault(r => r.Id == ruleId) is not { } rule)
            {
                problems.Add($"{candidate.Key} {candidate.Title}: no existing rule checks it; create a draft instead");
                continue;
            }

            progress?.Report($"writing a case for {rule.Id}: {candidate.Title}");
            try
            {
                var answer = Run(gateway, info, CasePrompt, CaseInput(rule, candidate, comments), usage, cancel);
                var bad = Code(answer, "bad") ?? throw new InvalidOperationException("the model wrote no code for the case");
                var name = string.Create(CultureInfo.InvariantCulture, $"bad: from review comments {today:yyyy-MM-dd} {candidate.Key}");
                AddCase.Add(project.Rules, rule.Id, name, Expectation.Finding, bad.File, bad.Code, bad.Line);
                cases.Add(new AddedCase(rule.Id, name, ExpectedFindings.RelativePath));
                done.Add(candidate.Key);
            }
            catch (InvalidOperationException ex)
            {
                problems.Add($"{candidate.Key} {candidate.Title}: {ex.Message}");
            }
        }

        Remove(project, analysis, done);
        return new CasesResult(cases, problems, usage.Cost);
    }

    /// <summary>Notes the chosen candidates in <c>evaluation/discovery.md</c> of the rule repository, so a later analysis
    /// leaves them out, and drops them from <c>candidates.json</c>. Returns their titles.</summary>
    public IReadOnlyList<string> Skip(Project project, IReadOnlyList<string> keys, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(keys);
        var analysis = Load(project) ?? throw new InvalidOperationException("no analysis yet: find candidates first");
        var chosen = Choose(analysis, keys);
        var file = Path.Join(project.Rules, SkippedFile);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var text = File.Exists(file) ? File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal) : SkippedHeader;
        var known = SkippedTitles(project.Rules);
        var lines = new StringBuilder(text.TrimEnd('\n') + "\n");
        foreach (var candidate in chosen.Where(c => !known.Contains(Normalize(c.Title))))
        {
            lines.Append("- ").Append(candidate.Title).Append(string.Create(CultureInfo.InvariantCulture, $" (skipped {today:yyyy-MM-dd})")).Append('\n');
        }

        File.WriteAllText(file, lines.ToString());
        Remove(project, analysis, [.. chosen.Select(c => c.Key)]);
        return [.. chosen.Select(c => c.Title)];
    }

    /// <summary>Titles of <c>evaluation/discovery.md</c>, compared without case and spaces.</summary>
    public static IReadOnlySet<string> SkippedTitles(string rulesFolder)
    {
        var file = Path.Join(rulesFolder, SkippedFile);
        return !File.Exists(file)
            ? new HashSet<string>(StringComparer.Ordinal)
            : File.ReadAllLines(file)
                .Select(l => SkippedLine().Match(l))
                .Where(m => m.Success)
                .Select(m => Normalize(m.Groups[1].Value))
                .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>One line per rule for the model: id, category, title and the first line of the objective.</summary>
    internal static string RuleIndex(IEnumerable<Rule> rules)
    {
        var text = new StringBuilder();
        foreach (var rule in rules.Where(r => r.Status != RuleStatus.Deprecated).OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            var objective = rule.Sections.GetValueOrDefault("Objective")?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
            text.Append("- ").Append(rule.Id).Append(" (").Append(rule.Category).Append(") ").Append(rule.Title);
            if (objective.Length > 0)
            {
                text.Append(": ").Append(objective);
            }

            text.Append('\n');
        }

        return text.ToString();
    }

    private static string Describe(DiscoveredComment comment)
    {
        var extension = comment.File is { } file ? Path.GetExtension(file) : "";
        var where = extension.Length > 0 ? "file " + extension : "no file";
        var state = comment.Status is "fixed" or "closed" ? "fixed" : "not fixed";
        return $"({where}, {state}) {OneLine(comment.Text)}";
    }

    private static string ReadPrompt(string levels) =>
        "You read review comments that people wrote in pull requests. For every comment decide whether it names a problem in the code "
        + "that a code review rule could check, and write that problem as one short English sentence, also when the comment is in "
        + "another language. Never name a person, a file or a project. Answer only with JSON: {\"comments\":[{\"index\":<number>,"
        + "\"kind\":\"problem|question|praise|noise\",\"problem\":\"<one English sentence>\",\"category\":\"<the category of the rule "
        + "that fits, or a new lowercase word>\",\"level\":\"<level id>\",\"rule\":\"<id of an existing rule that already checks this "
        + "problem, or null>\"}]}. One entry per comment. Levels: " + levels + ".";

    private const string GroupPrompt =
        "You get problems found in review comments, all of one category. Merge problems that mean the same into one candidate for a "
        + "code review rule. Answer only with JSON: {\"candidates\":[{\"title\":\"<short English title of a rule, at most 8 words>\","
        + "\"problem\":\"<one English sentence>\",\"comments\":[<numbers>],\"tool\":\"rule|analyzer|architecture test|scanner\"}]}. Every "
        + "number appears in exactly one candidate. tool: rule when the problem needs judgement about the changed code. analyzer when it can "
        + "be counted or looked up exactly (number of members or interfaces, naming patterns, missing attributes, unused code). "
        + "architecture test for dependencies between projects, namespaces or classes and for cycles. scanner for known vulnerabilities "
        + "and secrets in the repository.";

    /// <summary>The tool of an answer in words; null for "rule" and for anything unknown.</summary>
    private static string? BetterTool(string tool) => tool.ToLowerInvariant() switch
    {
        "analyzer" => "an analyzer",
        "architecture test" => "an architecture test",
        "scanner" => "a scanner",
        _ => null,
    };

    private static string DraftPrompt(YaarConfig config) =>
        "You write a code review rule in English from review comments. The model that checks the rule gets the changed files that match "
        + "appliesTo as a diff with three lines around each change and nothing else. It can read a file with read_file when it is part of the "
        + "change or the rule names its path; it cannot search. When the name of a document differs per folder, an instruction "
        + "says which folder to list with list_folder and at most how many folders. So: one concern per rule. appliesTo as narrow as possible, both sides when "
        + "two files must fit together. When the changed lines are not enough, one instruction says: Read the whole file with read_file. "
        + "fail points to one line and can be decided from what the model sees. doNotFlag names what looks similar and is fine. context "
        + "holds only what the model needs and cannot see, else null; for a file outside the change write <path: what it holds>, the person "
        + "fills it in. Never count or check dependencies between projects: an analyzer or a test does that. "
        + "Never name a person, a project, a company or a real file. Answer only with JSON: {\"title\":\"<at most 8 words>\","
        + "\"objective\":\"<two sentences: what and why>\",\"instructions\":[\"<what to check>\"],\"pass\":[\"<when the change passes>\"],"
        + "\"fail\":[\"<when it fails>\"],\"doNotFlag\":[\"<what not to report>\"],\"context\":[\"<what the model cannot see>\"] or null,\"appliesTo\":[\"<glob of files, e.g. **/*.cs>\"],"
        + "\"level\":\"<" + string.Join("|", config.Levels.Select(l => l.Id)) + ">\",\"severity\":\"critical|major|minor\","
        + "\"bad\":{\"file\":\"<invented path>\",\"line\":<line of the problem>,\"code\":\"<a short invented file that breaks the rule>\"},"
        + "\"good\":{\"file\":\"<invented path>\",\"code\":\"<the same file done right>\"}}. The code is synthetic, never copied from a comment.";

    private const string CasePrompt =
        "You write a test case for an existing code review rule from review comments: a short invented file that breaks the rule the way "
        + "the comments describe. Never name a person, a project or a real file. Answer only with JSON: {\"bad\":{\"file\":\"<invented path>\","
        + "\"line\":<line of the problem>,\"code\":\"<the file>\"}}.";

    private static string DraftInput(CommentCandidate candidate, IReadOnlyList<DiscoveredComment> comments) =>
        new StringBuilder()
            .Append("Category: ").Append(candidate.Category).Append('\n')
            .Append("Candidate: ").Append(candidate.Title).Append('\n')
            .Append("Problem: ").Append(candidate.Problem).Append('\n')
            .Append("Level suggested: ").Append(candidate.Level).Append('\n')
            .Append("Review comments:\n").Append(Examples(candidate, comments))
            .ToString();

    private static string CaseInput(Rule rule, CommentCandidate candidate, IReadOnlyList<DiscoveredComment> comments) =>
        new StringBuilder()
            .Append("Rule ").Append(rule.Id).Append(": ").Append(rule.Title).Append('\n')
            .Append("Objective: ").Append(OneLine(rule.Sections.GetValueOrDefault("Objective") ?? "")).Append('\n')
            .Append("Fail when: ").Append(OneLine(rule.Sections.GetValueOrDefault("Fail when") ?? "")).Append('\n')
            .Append("Problem: ").Append(candidate.Problem).Append('\n')
            .Append("Review comments:\n").Append(Examples(candidate, comments))
            .ToString();

    /// <summary>At most three comments of the candidate, fixed ones first.</summary>
    private static string Examples(CommentCandidate candidate, IReadOnlyList<DiscoveredComment> comments) =>
        string.Concat(candidate.Comments.Where(i => i >= 0 && i < comments.Count)
            .OrderByDescending(i => comments[i].Status is "fixed" or "closed").ThenBy(i => i).Take(3)
            .Select(i => "- " + Describe(comments[i]) + "\n"));

    private static CreatedDraft WriteDraft(string root, CommentCandidate candidate, JsonElement answer, DateOnly today)
    {
        var loaded = RuleLoader.Load(root);
        var title = OneLine(Text(answer, "title")) is { Length: > 0 } written ? written : candidate.Title;
        title = title.Replace("\"", "'", StringComparison.Ordinal).Replace("\\", "/", StringComparison.Ordinal);
        var category = candidate.Category;
        var id = NextId(root, loaded.Rules, category);
        var level = Level(Text(answer, "level") is { Length: > 0 } l ? l : candidate.Level, loaded.Config);
        var severity = Text(answer, "severity").ToLowerInvariant();
        severity = severity is "critical" or "major" or "minor" ? severity : "major";
        var applies = Strings(answer, "appliesTo").Where(g => !g.Contains('"', StringComparison.Ordinal) && !g.Contains('\\', StringComparison.Ordinal)).ToList();
        var bad = Code(answer, "bad") ?? throw new InvalidOperationException("the model wrote no bad case");
        var good = Code(answer, "good") ?? throw new InvalidOperationException("the model wrote no good case");

        var text = new StringBuilder()
            .Append("---\n")
            .Append("id: ").Append(id).Append('\n')
            .Append("title: \"").Append(title).Append("\"\n")
            .Append("enabled: true\n")
            .Append("level: ").Append(level).Append('\n')
            .Append("severity: ").Append(severity).Append('\n')
            .Append("tags: [discovery]\n");
        if (applies.Count > 0)
        {
            text.Append("applies_to:\n");
            foreach (var glob in applies)
            {
                text.Append("  - \"").Append(glob).Append("\"\n");
            }
        }

        text.Append("sources:\n")
            .Append(string.Create(CultureInfo.InvariantCulture, $"  - \"review comments (rule discovery, {today:yyyy-MM-dd})\"\n"))
            .Append("status: draft\n")
            .Append("---\n\n")
            .Append("# ").Append(title).Append("\n\n")
            .Append("## Objective\n\n").Append(OneLine(Text(answer, "objective")) is { Length: > 0 } objective ? objective : candidate.Problem).Append("\n\n");
        Section(text, "Instructions", Strings(answer, "instructions"), "Check the added and changed lines for: " + candidate.Problem);
        Section(text, "Pass when", Strings(answer, "pass"), "The changed lines do not show the problem.");
        Section(text, "Fail when", Strings(answer, "fail"), candidate.Problem);
        if (Strings(answer, "doNotFlag") is { Count: > 0 } exceptions)
        {
            Section(text, "Do not flag", exceptions, "");
        }

        if (Strings(answer, "context") is { Count: > 0 } context)
        {
            Section(text, "Context", context, "");
        }

        text.Append("## Finding\n\nEach finding contains the affected file and line, the violated principle, the source and a recommended fix.\n");

        var folder = Path.Join(root, RuleLoader.RulesFolder, category);
        Directory.CreateDirectory(folder);
        var file = Path.Join(folder, FileName(folder, title));
        File.WriteAllText(file, text.ToString());
        var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
        var reloaded = RuleLoader.Load(root);
        if (!reloaded.Rules.Any(r => r.Id == id))
        {
            File.Delete(file);
            throw new InvalidOperationException("the draft did not load: " + string.Join("; ", reloaded.Errors.Where(e => e.File == relative)));
        }

        try
        {
            AddCase.Add(root, id, "bad: from review comments", Expectation.Finding, bad.File, bad.Code, bad.Line);
            AddCase.Add(root, id, "good: from review comments", Expectation.Clean, good.File, good.Code, null);
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException($"{id} was written, its cases not: {ex.Message}", ex);
        }

        return new CreatedDraft(candidate.Key, id, relative, title);
    }

    private static void Section(StringBuilder text, string heading, List<string> items, string fallback)
    {
        List<string> lines = items.Count > 0 ? items : fallback.Length > 0 ? [fallback] : [];
        text.Append("## ").Append(heading).Append("\n\n");
        foreach (var line in lines)
        {
            text.Append("- ").Append(line).Append('\n');
        }

        text.Append('\n');
    }

    /// <summary>The id prefix of the category's rules (the most used one), else the category in capitals; the number after
    /// the highest one of that prefix in any rule file.</summary>
    private static string NextId(string root, IReadOnlyList<Rule> rules, string category)
    {
        var prefix = rules.Where(r => r.Category == category).Select(r => r.Id[..r.Id.LastIndexOf('-')])
            .GroupBy(p => p, StringComparer.Ordinal).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key).FirstOrDefault();
        if (prefix is null)
        {
            var letters = new string([.. category.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit)]);
            prefix = letters.Length == 0 || !char.IsAsciiLetter(letters[0]) ? "RULE" : letters[..Math.Min(6, letters.Length)];
        }

        var folder = Path.Join(root, RuleLoader.RulesFolder);
        var numbers = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories)
                .SelectMany(f => File.ReadLines(f).Take(20))
                .Select(l => IdLine().Match(l))
                .Where(m => m.Success && m.Groups[1].Value == prefix)
                .Select(m => int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))
            : [];
        var next = numbers.DefaultIfEmpty(0).Max() + 1;
        return string.Create(CultureInfo.InvariantCulture, $"{prefix}-{next:000}");
    }

    private static string FileName(string folder, string title)
    {
        var slug = string.Join('-', SlugParts().Matches(title.ToLowerInvariant()).Select(m => m.Value)).Trim('-');
        slug = slug.Length == 0 ? "rule" : slug[..Math.Min(60, slug.Length)].Trim('-');
        var name = slug + ".md";
        for (var i = 2; File.Exists(Path.Join(folder, name)); i++)
        {
            name = string.Create(CultureInfo.InvariantCulture, $"{slug}-{i}.md");
        }

        return name;
    }

    private static List<CommentCandidate> Choose(CommentAnalysis analysis, IReadOnlyList<string> keys)
    {
        var chosen = new List<CommentCandidate>();
        foreach (var key in keys.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            chosen.Add(analysis.Candidates.FirstOrDefault(c => c.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"no candidate '{key}' in the last analysis", nameof(keys)));
        }

        return chosen;
    }

    private void Save(Project project, CommentAnalysis analysis)
    {
        var folder = new DiscoveryService(_environment).Folder(project);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Join(folder, CandidatesFile), JsonSerializer.Serialize(analysis, Json));
    }

    private void Remove(Project project, CommentAnalysis analysis, List<string> keys)
    {
        if (keys.Count > 0)
        {
            Save(project, analysis with { Candidates = [.. analysis.Candidates.Where(c => !keys.Contains(c.Key))] });
        }
    }

    private static JsonElement Run(ModelGateway gateway, ModelInfo model, string system, string user, Usage usage, CancellationToken cancel)
    {
        var result = gateway.RunAsync(model, system, user, cancellationToken: cancel).GetAwaiter().GetResult();
        usage.Add(result);
        return result.Json;
    }

    private static List<JsonElement> Items(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList()
            : [];

    private static string Text(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim()
            : "";

    private static int? Int(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;

    private static List<int> Ints(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out _)).Select(e => e.GetInt32())]
            : [];

    private static List<string> Strings(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => OneLine(e.GetString()!)).Where(s => s.Length > 0)]
            : [];

    private static (string File, string Code, int? Line)? Code(JsonElement json, string name)
    {
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var file = Text(value, "file").Replace('\\', '/').TrimStart('/');
        var code = value.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString()! : "";
        if (file.Length == 0 || file.Contains("..", StringComparison.Ordinal) || code.Trim().Length == 0)
        {
            return null;
        }

        return (file, code, Int(value, "line") is { } line && line > 0 ? (int?)line : null);
    }

    private static string Category(string text)
    {
        var category = new string([.. text.Trim().ToLowerInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c == '-')]);
        return category.Length == 0 ? "general" : category;
    }

    private static string Level(string text, YaarConfig config) =>
        config.Levels.FirstOrDefault(l => l.Id.Equals(text.Trim(), StringComparison.OrdinalIgnoreCase))?.Id
        ?? config.Levels.FirstOrDefault(l => l.Id == "L2")?.Id
        ?? config.Levels[0].Id;

    private static string OneLine(string text) => string.Join(' ', text.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim())).Trim();

    private static readonly char[] LineBreaks = ['\r', '\n', '\t'];

    private static string Normalize(string title) => string.Concat(title.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    [GeneratedRegex(@"^- (.+?) \(skipped \d{4}-\d{2}-\d{2}\)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex SkippedLine();

    [GeneratedRegex(@"^id:\s*([A-Z][A-Z0-9]*)-([0-9]{3,})\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdLine();

    [GeneratedRegex("[a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex SlugParts();

    /// <summary>One comment as the model read it.</summary>
    private sealed record ReadComment(string Problem, string Category, string Level, string? Rule);

    /// <summary>Calls, tokens and cost of the calls of one run.</summary>
    private sealed class Usage
    {
        public int Calls { get; private set; }

        public long Input { get; private set; }

        public long Output { get; private set; }

        public decimal? Cost { get; private set; }

        public int Unpriced { get; private set; }

        public void Add(GatewayResult result)
        {
            Calls++;
            Input += result.InputTokens;
            Output += result.OutputTokens;
            if (result.CostUsd is { } usd)
            {
                Cost = (Cost ?? 0) + usd;
            }
            else
            {
                Unpriced++;
            }
        }
    }
}
