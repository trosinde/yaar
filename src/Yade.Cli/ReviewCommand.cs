using System.Globalization;
using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Gym;
using Yade.Core.Models;
using Yade.Core.Review;
using Yade.Core.Stats;

namespace Yade.Cli;

/// <summary><c>yade review prs|run|overview|show|apply|false-positive|missed</c> (changes add-local-review, add-rule-improvement,
/// add-review-batch-skill).</summary>
internal static class ReviewCommand
{
    private static readonly string[] Options =
        ["--repo", "--pr", "--rule", "--set", "--category", "--status", "--finding", "--models-file", "--cache", "--reviews", "--parallel",
         "--api-version", "--target-branch", "--context", "--file", "--line", "--stats"];

    /// <summary>Options without a value.</summary>
    private static readonly string[] Flags = ["--all"];

    /// <summary>Runs a review command; returns the exit code, or null for an unknown command. <paramref name="aligned"/>
    /// prints tables framed for a console instead of Markdown.</summary>
    public static int? Run(
        string[] args,
        TextWriter output,
        Func<string, string?> environment,
        HttpMessageHandler? handler = null,
        IKeyStore? store = null,
        bool aligned = false)
    {
        var positional = new List<string>();
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(args[i]);
            }
            else if (Array.IndexOf(Flags, args[i]) >= 0)
            {
                options[args[i]] = "true";
            }
            else if (Array.IndexOf(Options, args[i]) >= 0 && i + 1 < args.Length)
            {
                options[args[i]] = args[++i];
            }
            else
            {
                return null;
            }
        }

        if (positional is not (["prs"] or ["run", _] or ["overview", _] or ["show"] or ["apply"] or ["false-positive", _] or ["missed", _]) || !options.TryGetValue("--repo", out var repo))
        {
            return null;
        }

        try
        {
            var token = environment(AzureDevOpsHost.TokenVariable);
            using var hostHandler = handler is null ? new HttpClientHandler { UseDefaultCredentials = token is null } : null;
            using var hostClient = new HttpClient((HttpMessageHandler?)hostHandler ?? handler!, disposeHandler: false);
            var host = new AzureDevOpsHost(hostClient, AzureDevOpsRepo.Parse(repo), token,
                options.GetValueOrDefault("--api-version", AzureDevOpsHost.DefaultApiVersion));
            var reviews = ReviewStore.ResolveFolder(options.GetValueOrDefault("--reviews"), environment);
            return positional[0] switch
            {
                "prs" => ListPullRequests(host, options.GetValueOrDefault("--target-branch"), output),
                "run" => Review(positional[1], repo, host, options, reviews, output, environment, handler, store),
                "overview" => Overview(positional[1], repo, options, reviews, output, aligned),
                "show" => Show(repo, options, reviews, output, environment),
                "apply" => Apply(repo, host, options, reviews, output),
                "missed" => Missed(positional[1], repo, options, reviews, output),
                _ => FalsePositive(positional[1], repo, host, options, reviews, output),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException
            or HttpRequestException or TaskCanceledException or PlatformNotSupportedException or System.ComponentModel.Win32Exception)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int ListPullRequests(AzureDevOpsHost host, string? targetBranch, TextWriter output)
    {
        var prs = host.ListActiveAsync(targetBranch).GetAwaiter().GetResult();
        if (prs.Count == 0)
        {
            output.WriteLine(targetBranch is null ? "No open pull requests." : $"No open pull requests into {targetBranch}.");
            return 0;
        }

        foreach (var pr in prs)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"#{pr.Id}  {pr.Title}  {pr.Author}  {Branch(pr.SourceRef)} -> {Branch(pr.TargetRef)}  {pr.Created:yyyy-MM-dd}"));
        }

        return 0;
    }

    private static int Review(
        string root,
        string repo,
        AzureDevOpsHost host,
        Dictionary<string, string> options,
        string reviews,
        TextWriter output,
        Func<string, string?> environment,
        HttpMessageHandler? handler,
        IKeyStore? store)
    {
        var id = PullRequest(options);
        var parallel = options.TryGetValue("--parallel", out var p)
            ? int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 ? n : throw new ArgumentException("--parallel expects a whole number of at least 1")
            : 4;
        var loaded = RuleLoader.Load(root);
        var ruleId = options.GetValueOrDefault("--rule");
        var set = options.GetValueOrDefault("--set");
        var category = options.GetValueOrDefault("--category");
        var status = options.GetValueOrDefault("--status") switch
        {
            null => (RuleStatus?)null,
            "observe" => RuleStatus.Observe,
            "released" => RuleStatus.Released,
            _ => throw new ArgumentException("--status expects observe or released"),
        };
        var rules = Reviewer.Select(loaded.Rules, ruleId, set, category, status);
        var pr = host.GetAsync(id).GetAwaiter().GetResult();
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"PR {pr.Id} {pr.Title} ({pr.Author}) {Branch(pr.SourceRef)} -> {Branch(pr.TargetRef)}"));
        if (rules.Count == 0)
        {
            output.WriteLine(category is null && status is null
                ? "No rules to run: no rule is observe or released (use --rule <id> for a single rule)."
                : "No rules to run: no enabled rule matches " + Reviewer.Describe(null, set, category, status) + ".");
            return 0;
        }

        var settings = ModelSettings.Load(ModelSettings.ResolvePath(options.GetValueOrDefault("--models-file"), environment));
        var key = ModelAccess.ReadKey(settings, environment, store);
        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        using var access = new ModelAccess(settings, http, key, environment);
        var catalog = access.Catalog();
        var git = new GitRunner();
        var cache = new RepoCache(new CacheLayout(CacheLayout.ResolveRoot(options.GetValueOrDefault("--cache"), environment)), git);
        var rulesCommit = git.Run(root, "rev-parse", "HEAD") is { Succeeded: true } head ? head.Output : null;
        var result = new Reviewer(access.Gateway(), cache, git)
            .ReviewAsync(repo, pr, rules, catalog.Require, rulesCommit, parallel).GetAwaiter().GetResult()
            with { Selection = Reviewer.Describe(ruleId, set, category, status) };

        output.WriteLine("Rules: " + string.Join(", ", result.Rules)
            + (result.Skipped.Count > 0 ? " · skipped: " + string.Join(", ", result.Skipped) : ""));
        foreach (var finding in result.Findings)
        {
            output.WriteLine(Reviewer.Line(finding));
            if (!string.IsNullOrWhiteSpace(finding.Fix))
            {
                output.WriteLine("    Fix: " + finding.Fix);
            }
        }

        foreach (var error in result.Errors)
        {
            output.WriteLine("error: " + error);
        }

        var file = ReviewStore.Save(reviews, result);
        // Single-rule runs (rule development and improvement) would distort the usage statistics.
        if (!options.ContainsKey("--rule"))
        {
            if (loaded.Config.Stats.Enabled)
            {
                RecordUsage(root, result, git, UsageOutbox.ResolveFolder(options.GetValueOrDefault("--stats"), environment), output, environment);
            }
            else
            {
                output.WriteLine("Usage statistics: switched off in yade.json.");
            }
        }

        var cost = result.CostUsd is { } c ? c.ToString("0.000", CultureInfo.InvariantCulture) + " USD" : "cost unknown";
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{result.Findings.Count} findings · {cost} · saved {file}"));
        if (rules.All(r => r.Status == RuleStatus.Draft))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Rule improvement: nothing is posted. Next: yade review show --repo {repo} --pr {pr.Id}  ·  false-positive --finding <n>  ·  missed --rule <id> --file <path> --line <n>"));
        }
        else if (result.Findings.Count > 0)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Next: yade review apply --repo {repo} --pr {pr.Id} --finding <n>[,<n>]  or  yade review false-positive <rules> --repo {repo} --pr {pr.Id} --finding <n>"));
        }

        return result.Errors.Count == 0 ? 0 : 1;
    }

    /// <summary>Writes the usage record of the review into the local outbox (change add-rule-usage-stats, design D2).
    /// Never fails the review: a problem becomes a warning.</summary>
    private static void RecordUsage(
        string root, ReviewResult result, GitRunner git, string folder, TextWriter output, Func<string, string?> environment)
    {
        var remote = git.Run(root, "remote", "get-url", "origin");
        if (!remote.Succeeded || remote.Output.Length == 0)
        {
            output.WriteLine("Usage statistics: not recorded, the rule folder has no remote 'origin' to collect them into.");
            return;
        }

        try
        {
            var record = UsageRecord.From(result, remote.Output, pipeline: !string.IsNullOrEmpty(environment("TF_BUILD")),
                SetupCommand.FullVersion, DateTimeOffset.UtcNow);
            new UsageOutbox(folder).Write(record);
            output.WriteLine("Usage statistics: recorded; collect with: yade stats collect");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            output.WriteLine($"warning: usage statistics not recorded ({folder}): {ex.Message}");
        }
    }

    /// <summary>Findings of the saved review with the code around each line; the finding line is marked with
    /// <c>&gt;&gt;</c>. Reads single files of the source commit from the repository cache; posts nothing.</summary>
    /// <summary><c>yade review overview &lt;root&gt; --repo &lt;url&gt; --pr &lt;id&gt;[,&lt;id&gt;…] [--all]</c>: matrix of the
    /// saved reviews, no model call (change add-review-batch-skill).</summary>
    private static int Overview(string root, string repo, Dictionary<string, string> options, string reviews, TextWriter output, bool aligned)
    {
        var ids = options.GetValueOrDefault("--pr")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(text => int.TryParse(text.TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                ? n
                : throw new ArgumentException($"--pr expects pull request numbers, e.g. --pr 41,42; '{text}' is not one"))
            .ToList();
        if (ids is not { Count: > 0 })
        {
            throw new ArgumentException("--pr expects pull request numbers, e.g. --pr 41,42");
        }

        var saved = ids.Select(id => (PullRequest: id,
            Review: File.Exists(ReviewStore.PathOf(reviews, repo, id)) ? ReviewStore.Load(reviews, repo, id) : null)).ToList();
        var statuses = RuleLoader.Load(root).Rules.ToDictionary(r => r.Id, r => r.Status, StringComparer.Ordinal);
        var selection = string.Join(" | ", saved.Select(s => s.Review?.Selection).OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        var previous = OverviewStore.Load(reviews, repo, selection);
        var (view, snapshot) = ReviewOverview.Build(AzureDevOpsRepo.Parse(repo).Repository, saved, statuses, previous,
            options.ContainsKey("--all"), DateTimeOffset.Now);
        OverviewStore.Save(reviews, repo, selection, snapshot);

        output.WriteLine(view.Header);
        if (!string.IsNullOrEmpty(view.Status))
        {
            output.WriteLine(view.Status);
        }

        foreach (var table in view.Tables)
        {
            output.WriteLine();
            TextTable.Write(output, table.Columns, table.Rows, aligned);
        }

        output.WriteLine();
        foreach (var note in view.Notes)
        {
            output.WriteLine(note);
        }

        output.WriteLine(view.Legend);
        return 0;
    }

    private static int Show(string repo, Dictionary<string, string> options, string reviews, TextWriter output, Func<string, string?> environment)
    {
        var id = PullRequest(options);
        var review = ReviewStore.Load(reviews, repo, id);
        var findings = options.ContainsKey("--finding") ? Selected(review, options) : [.. review.Findings];
        var context = options.TryGetValue("--context", out var c)
            ? int.TryParse(c, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= 50 ? n : throw new ArgumentException("--context expects a whole number from 0 to 50")
            : 3;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"PR {review.PullRequest} {review.Title} · {findings.Count} findings · rules {string.Join(", ", review.Rules)} · nothing is posted"));
        if (findings.Count == 0)
        {
            return 0;
        }

        var git = new GitRunner();
        var cache = new RepoCache(new CacheLayout(CacheLayout.ResolveRoot(options.GetValueOrDefault("--cache"), environment)), git);
        cache.EnsureCommit(review.CloneUrl, review.SourceRef, review.SourceCommit);
        var files = new CommitFiles(git, cache.ClonePath(review.CloneUrl), review.SourceCommit);
        foreach (var finding in findings)
        {
            output.WriteLine();
            output.WriteLine("### " + Reviewer.Line(finding));
            if (!string.IsNullOrWhiteSpace(finding.Fix))
            {
                output.WriteLine("Fix: " + finding.Fix);
            }

            if (finding.File is null)
            {
                continue;
            }

            string? text;
            try
            {
                text = files.Read(finding.File);
            }
            catch (ArgumentException)
            {
                text = null;
            }

            if (text is null)
            {
                output.WriteLine($"(file {finding.File} is not in the pull request)");
                continue;
            }

            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            if (lines.Length > 0 && lines[^1].Length == 0)
            {
                lines = lines[..^1];
            }

            var line = finding.Line is { } l && l >= 1 && l <= lines.Length ? l : (int?)null;
            var from = line is { } at ? Math.Max(1, at - context) : 1;
            var to = line is { } end ? Math.Min(lines.Length, end + context) : Math.Min(lines.Length, (2 * context) + 1);
            output.WriteLine("```");
            for (var i = from; i <= to; i++)
            {
                output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{(i == line ? ">>" : "  ")} {i,4} | {lines[i - 1]}"));
            }

            output.WriteLine("```");
        }

        return 0;
    }

    /// <summary>A problem the rule did not find becomes a bad case of the pull request.</summary>
    private static int Missed(string root, string repo, Dictionary<string, string> options, string reviews, TextWriter output)
    {
        var id = PullRequest(options);
        var review = ReviewStore.Load(reviews, repo, id);
        var ruleId = options.GetValueOrDefault("--rule") ?? throw new ArgumentException("--rule expects the id of the rule that missed it");
        if (!RuleLoader.Load(root).Rules.Any(r => r.Id == ruleId))
        {
            throw new ArgumentException($"rule {ruleId} is not in {root}");
        }

        var file = options.GetValueOrDefault("--file") ?? throw new ArgumentException("--file expects the path of the file in the pull request");
        int? line = options.TryGetValue("--line", out var text)
            ? int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 ? n : throw new ArgumentException("--line expects a line number")
            : null;
        var at = line is { } number ? ":" + number.ToString(CultureInfo.InvariantCulture) : "";
        var name = string.Create(CultureInfo.InvariantCulture, $"bad: missed in pull request {id} {file}{at}");
        AddCase.AddPullRequest(root, ruleId, name, Expectation.Finding,
            new PullRequestRef(review.CloneUrl, review.SourceRef, review.BaseCommit, review.SourceCommit), file, line);
        output.WriteLine($"Added '{name}' to {ruleId} in {ExpectedFindings.RelativePath}; measure the rule again.");
        return 0;
    }

    private static int Apply(string repo, AzureDevOpsHost host, Dictionary<string, string> options, string reviews, TextWriter output)
    {
        var id = PullRequest(options);
        var review = ReviewStore.Load(reviews, repo, id);
        var findings = Selected(review, options);
        var pr = host.GetAsync(id).GetAwaiter().GetResult();
        if (!pr.SourceCommit.Equals(review.SourceCommit, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"pull request changed since the review (now {pr.SourceCommit[..12]}); run yade review run again");
        }

        foreach (var finding in findings)
        {
            host.PostCommentAsync(id, finding.File, finding.Line, Reviewer.Comment(finding, review.RulesCommit)).GetAwaiter().GetResult();
            output.WriteLine("Posted " + Reviewer.Line(finding));
        }

        return 0;
    }

    private static int FalsePositive(string root, string repo, AzureDevOpsHost host, Dictionary<string, string> options, string reviews, TextWriter output)
    {
        _ = host;
        var id = PullRequest(options);
        var review = ReviewStore.Load(reviews, repo, id);
        foreach (var finding in Selected(review, options))
        {
            if (finding.File is null)
            {
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                    $"finding {finding.Number} names no file; it cannot become a test case"));
            }

            var name = string.Create(CultureInfo.InvariantCulture, $"good: false positive in pull request {id} {finding.File}:{finding.Line}");
            AddCase.AddPullRequest(root, finding.RuleId, name, Expectation.Clean,
                new PullRequestRef(review.CloneUrl, review.SourceRef, review.BaseCommit, review.SourceCommit), finding.File, null);
            output.WriteLine($"Added '{name}' to {finding.RuleId} in {ExpectedFindings.RelativePath}; measure the rule again.");
        }

        return 0;
    }

    private static int PullRequest(Dictionary<string, string> options) =>
        options.TryGetValue("--pr", out var text) && int.TryParse(text.TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : throw new ArgumentException("--pr expects a pull request number");

    private static List<ReviewFinding> Selected(ReviewResult review, Dictionary<string, string> options)
    {
        var numbers = options.GetValueOrDefault("--finding")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? throw new ArgumentException("--finding expects finding numbers, e.g. --finding 1,3");
        return numbers.Select(text =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && review.Findings.FirstOrDefault(f => f.Number == number) is { } finding
                ? finding
                : throw new ArgumentException($"finding '{text}' is not in the review")).ToList();
    }

    private static string Branch(string gitRef) =>
        gitRef.StartsWith("refs/heads/", StringComparison.Ordinal) ? gitRef["refs/heads/".Length..] : gitRef;
}
