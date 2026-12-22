using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Core.Review;

namespace Yaar.Cli;

/// <summary><c>yaar review prs|run|pipeline|overview|show|apply|false-positive|missed|group</c> (changes add-local-review, add-rule-improvement,
/// add-review-batch-skill).</summary>
internal static class ReviewCommand
{
    private static readonly string[] Options =
        ["--repo", "--pr", "--rule", "--set", "--category", "--status", "--finding", "--models-file", "--cache", "--reviews", "--parallel",
         "--api-version", "--target-branch", "--context", "--file", "--line", "--stats", "--fail-on", "--reason", "--comment"];

    /// <summary>Options without a value.</summary>
    private static readonly string[] Flags = ["--all", "--open", "--no-comments", "--yes"];

    /// <summary>Variables of Azure Pipelines that fill <c>--repo</c> and <c>--pr</c> of <c>review pipeline</c>.</summary>
    internal const string PipelineRepository = "BUILD_REPOSITORY_URI";
    internal const string PipelinePullRequest = "SYSTEM_PULLREQUEST_PULLREQUESTID";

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

        if (positional is ["pipeline", _])
        {
            // In Azure Pipelines the repository and the pull request come from the build (change add-pipeline).
            if (!options.ContainsKey("--repo") && environment(PipelineRepository) is { Length: > 0 } uri)
            {
                options["--repo"] = uri;
            }

            if (!options.ContainsKey("--pr") && environment(PipelinePullRequest) is { Length: > 0 } id)
            {
                options["--pr"] = id;
            }
        }

        if (positional is not (["prs"] or ["run", _] or ["pipeline", _] or ["overview", _] or ["show"] or ["apply"] or ["false-positive", _] or ["missed", _] or ["group", _])
            || !options.TryGetValue("--repo", out var repo))
        {
            return null;
        }

        try
        {
            using var review = new ReviewService(new YaarEnvironment(environment, store, handler), repo,
                options.GetValueOrDefault("--api-version"), options.GetValueOrDefault("--reviews"));
            return positional[0] switch
            {
                "prs" => ListPullRequests(review, options.GetValueOrDefault("--target-branch"), output),
                "run" => Review(review, positional[1], repo, options, output),
                "pipeline" => Pipeline(review, positional[1], options, output, environment("TF_BUILD") is { } tf && tf.Equals("true", StringComparison.OrdinalIgnoreCase)),
                "overview" => Overview(review, positional[1], options, output, aligned),
                "show" => Show(review, options, output),
                "apply" => Apply(review, options, output),
                "group" => Group(review, positional[1], options, output),
                "missed" => Missed(review, positional[1], options, output),
                _ => FalsePositive(review, positional[1], options, output),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException
            or HttpRequestException or TaskCanceledException or PlatformNotSupportedException or System.ComponentModel.Win32Exception)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary><c>yaar review pipeline &lt;rules&gt; [--repo &lt;url&gt;] [--pr &lt;id&gt;] [--category &lt;c&gt;] [--fail-on
    /// major|critical|none] [--no-comments]</c>: the pull request check of the pipeline (change add-pipeline). Runs the
    /// released rules, posts findings not commented yet, writes Azure Pipelines issues when <paramref name="pipeline"/>,
    /// and returns 2 when a finding is at or above <c>--fail-on</c> (default major), so the build validation fails.</summary>
    private static int Pipeline(ReviewService review, string root, Dictionary<string, string> options, TextWriter output, bool pipeline)
    {
        var pr = PullRequest(options);
        Severity? failAt = options.GetValueOrDefault("--fail-on", "major") switch
        {
            "major" => Severity.Major,
            "critical" => Severity.Critical,
            "minor" => Severity.Minor,
            "none" => null,
            var other => throw new ArgumentException($"--fail-on expects critical, major, minor or none, not '{other}'"),
        };
        var parallel = options.TryGetValue("--parallel", out var p)
            ? int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 ? n : throw new ArgumentException("--parallel expects a whole number of at least 1")
            : new ReviewRunOptions().Parallel;
        var run = new ReviewRunOptions(options.GetValueOrDefault("--models-file"), options.GetValueOrDefault("--cache"), parallel, options.GetValueOrDefault("--stats"));
        var version = typeof(ReviewCommand).Assembly.GetName().Version?.ToString() ?? "0.0.0";
        var gate = review.Gate(root, pr, options.GetValueOrDefault("--category"), failAt, !options.ContainsKey("--no-comments"), run, version);
        var result = gate.Review;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"YAAR pull request check · #{pr} · {result.Rules.Count} released rules · {result.Findings.Count} findings · {ReviewCost.Text(result)}"));
        foreach (var finding in result.Findings)
        {
            output.WriteLine(Reviewer.Line(finding));
            if (pipeline)
            {
                var type = failAt is { } at && finding.Severity <= at ? "error" : "warning";
                output.WriteLine(Issue(type, finding.File, finding.Line, finding.RuleId, $"{finding.RuleId} {finding.RuleTitle}: {finding.Message}"));
            }
        }

        foreach (var error in result.Errors)
        {
            output.WriteLine("warning: " + error);
            if (pipeline)
            {
                output.WriteLine(Issue("warning", null, null, null, "YAAR: " + error));
            }
        }

        if (!options.ContainsKey("--no-comments"))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Comments: {gate.Posted.Count} posted, {gate.AlreadyCommented.Count} already on the pull request."));
        }

        var ran = (result.Runs ?? []).Count(r => r.Outcome is RuleOutcome.Checked or RuleOutcome.Finding);
        if (result.Errors.Count > 0 && ran == 0)
        {
            output.WriteLine("error: no released rule could be checked; the check did not run (see the warnings).");
            return 1;
        }

        if (gate.Failed)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Gate: {gate.Failing.Count} findings at {Name(failAt!.Value)} or above: action required, the build fails."));
            return 2;
        }

        output.WriteLine(failAt is null ? "Gate: off (--fail-on none)." : $"Gate: passed, no finding at {Name(failAt.Value)} or above.");
        return 0;
    }

    private static string Name(Severity severity) => severity.ToString().ToLowerInvariant();

    /// <summary>An Azure Pipelines logging command <c>##vso[task.logissue …]</c>; values escaped as the agent expects.</summary>
    internal static string Issue(string type, string? file, int? line, string? code, string message)
    {
        static string Property(string value) => value.Replace("%", "%AZP25", StringComparison.Ordinal).Replace(";", "%3B", StringComparison.Ordinal)
            .Replace("\r", "%0D", StringComparison.Ordinal).Replace("\n", "%0A", StringComparison.Ordinal).Replace("]", "%5D", StringComparison.Ordinal);
        static string Text(string value) => value.Replace("%", "%AZP25", StringComparison.Ordinal)
            .Replace("\r", "%0D", StringComparison.Ordinal).Replace("\n", "%0A", StringComparison.Ordinal);
        var properties = "type=" + type
            + (file is null ? "" : ";sourcepath=" + Property(file))
            + (line is { } l ? ";linenumber=" + l.ToString(CultureInfo.InvariantCulture) : "")
            + (code is null ? "" : ";code=" + Property(code));
        return "##vso[task.logissue " + properties + ";]" + Text(message);
    }

    private static int ListPullRequests(ReviewService review, string? targetBranch, TextWriter output)
    {
        var prs = review.OpenPullRequests(targetBranch);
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

    private static int Review(ReviewService review, string root, string repo, Dictionary<string, string> options, TextWriter output)
    {
        var id = PullRequest(options);
        var parallel = options.TryGetValue("--parallel", out var p)
            ? int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 ? n : throw new ArgumentException("--parallel expects a whole number of at least 1")
            : 4;
        RuleStatus? status = options.GetValueOrDefault("--status") switch
        {
            null => null,
            "observe" => RuleStatus.Observe,
            "released" => RuleStatus.Released,
            _ => throw new ArgumentException("--status expects observe or released"),
        };
        var selection = new ReviewSelection(options.GetValueOrDefault("--rule"), options.GetValueOrDefault("--set"), options.GetValueOrDefault("--category"), status);
        var plan = review.Plan(root, id, selection);
        var rules = plan.Rules;
        var pr = plan.PullRequest;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"PR {pr.Id} {pr.Title} ({pr.Author}) {Branch(pr.SourceRef)} -> {Branch(pr.TargetRef)}"));
        if (rules.Count == 0)
        {
            output.WriteLine(selection.Category is null && status is null
                ? "No rules to run: no rule is observe or released (use --rule <id> for a single rule)."
                : "No rules to run: no enabled rule matches " + Reviewer.Describe(null, selection.Set, selection.Category, status) + ".");
            return 0;
        }

        var run = new ReviewRunOptions(options.GetValueOrDefault("--models-file"), options.GetValueOrDefault("--cache"), parallel,
            options.GetValueOrDefault("--stats"));
        // A single rule is run to see what it does now; otherwise only the rules without a result (change rerun-missing-rules).
        var before = review.Saved(pr.Id);
        var missing = selection.RuleId is not null || options.ContainsKey("--all")
            ? new MissingRules(rules, 0, 0)
            : ReviewSchedule.Missing(before, pr, rules);
        if (missing.Rules.Count == 0)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Unchanged: all {missing.Kept} rules have a result for commit {pr.SourceCommit[..Math.Min(12, pr.SourceCommit.Length)]}. Run them again with --all; the findings: yaar review show --repo {repo} --pr {pr.Id}"));
            return 0;
        }

        plan = plan with { Rules = missing.Rules };
        var result = review.Run(plan, run);
        // Saved first: the numbers of the findings are those of the saved review, which "apply" uses.
        var saved = review.Save(plan, result, run, SetupCommand.FullVersion);
        var findings = saved.Review.Findings.Where(f => result.Rules.Contains(f.RuleId, StringComparer.Ordinal)).ToList();

        output.WriteLine("Rules: " + string.Join(", ", result.Rules)
            + (result.Skipped.Count > 0 ? " · skipped: " + string.Join(", ", result.Skipped) : ""));
        if (missing.Kept > 0)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Kept: {missing.Kept} rules with a result for this commit, {saved.Review.Findings.Count - findings.Count} findings. --all runs them again."));
        }

        foreach (var finding in findings)
        {
            output.WriteLine(Reviewer.Line(finding));
            if (finding.Code is { Length: > 0 } code)
            {
                output.WriteLine("    Code: " + code);
            }

            if (!string.IsNullOrWhiteSpace(finding.Fix))
            {
                output.WriteLine("    Fix: " + finding.Fix);
            }

            if (finding.CodeWarning is { } warning)
            {
                output.WriteLine("    Note: " + warning);
            }
        }

        WriteGroups(saved.Review, output);
        foreach (var error in result.Errors)
        {
            output.WriteLine("error: " + error);
        }

        if ((result.Runs ?? []).Where(r => r.LimitReached).Select(r => r.RuleId).ToList() is { Count: > 0 } limited)
        {
            output.WriteLine("Note: " + ReviewWorkflow.AtLimit + ", the rule may not have seen everything: " + string.Join(", ", limited));
        }

        switch (saved.Usage)
        {
            case UsageRecording.SwitchedOff:
                output.WriteLine("Usage statistics: switched off in yaar.json; recorded for the cost only.");
                break;
            case UsageRecording.NoRemote:
                output.WriteLine("Usage statistics: not collected, the rule folder has no remote 'origin'; costs are counted on this computer only.");
                break;
            case UsageRecording.Recorded:
                output.WriteLine("Usage statistics: recorded; collect with: yaar stats collect");
                break;
            case UsageRecording.Failed:
                output.WriteLine("warning: usage statistics not recorded " + saved.UsageProblem);
                break;
        }

        var cost = ReviewCost.Text(result);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{findings.Count} findings · {cost} · saved {saved.File}"));
        if (rules.All(r => r.Status == RuleStatus.Draft))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Rule improvement: nothing is posted. Next: yaar review show --repo {repo} --pr {pr.Id}  ·  false-positive --finding <n>  ·  missed --rule <id> --file <path> --line <n>"));
        }
        else if (findings.Count > 0)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"Next: yaar review apply --repo {repo} --pr {pr.Id} --finding <n>[,<n>]  or  yaar review false-positive <rules> --repo {repo} --pr {pr.Id} --finding <n>"));
        }

        return result.Errors.Count == 0 ? 0 : 1;
    }

    /// <summary><c>yaar review overview &lt;root&gt; --repo &lt;url&gt; --pr &lt;id&gt;[,&lt;id&gt;…] [--all] [--open]</c>: matrix of the
    /// saved reviews, one table per rule category, no model call, and a link to the same overview as an HTML page
    /// (changes add-review-batch-skill and change-overview-by-category); <c>--open</c> shows the page in the browser,
    /// without <c>--pr</c> the page of the last overview.</summary>
    private static int Overview(ReviewService review, string root, Dictionary<string, string> options, TextWriter output, bool aligned)
    {
        if (options.ContainsKey("--open") && !options.ContainsKey("--pr"))
        {
            // Not a new overview: that would replace the snapshot and lose the "new" marks.
            var last = review.LastPage() ?? throw new InvalidOperationException("no overview yet; run: yaar review overview --pr <id>[,<id>]");
            Open(last, output);
            return 0;
        }

        var ids = options.GetValueOrDefault("--pr")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(text => int.TryParse(text.TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                ? n
                : throw new ArgumentException($"--pr expects pull request numbers, e.g. --pr 41,42; '{text}' is not one"))
            .ToList();
        if (ids is not { Count: > 0 })
        {
            throw new ArgumentException("--pr expects pull request numbers, e.g. --pr 41,42");
        }

        var overview = review.Overview(root, ids, options.ContainsKey("--all"));
        var view = overview.View;
        output.WriteLine(view.Header);
        if (!string.IsNullOrEmpty(view.Status))
        {
            output.WriteLine();
            output.WriteLine(view.Status);
        }

        foreach (var table in view.Tables)
        {
            output.WriteLine();
            if (table.Title.Length > 0)
            {
                output.WriteLine(aligned ? table.Title : "### " + table.Title);
                output.WriteLine();
            }

            TextTable.Write(output, table.Columns, table.Rows, aligned);
            if (table.Note is not null)
            {
                output.WriteLine();
                output.WriteLine(table.Note);
            }
        }

        // Markdown joins lines without a blank line between them into one paragraph.
        foreach (var note in view.Notes.Append(view.Legend))
        {
            output.WriteLine();
            output.WriteLine(note);
        }

        output.WriteLine();
        if (overview.Page is not { } page)
        {
            output.WriteLine("warning: the overview page was not written: " + overview.PageProblem);
            return 0;
        }

        output.WriteLine(aligned ? "Overview page: " + page : "[Open the overview in the browser](" + Link(page) + ")");
        if (options.ContainsKey("--open"))
        {
            output.WriteLine();
            Open(page, output);
        }

        return 0;
    }

    private static void Open(string page, TextWriter output) =>
        output.WriteLine(ReviewService.OpenPage(page) ? "Opened in the browser: " + page : "The browser could not be started; open this file: " + page);

    /// <summary>The file as a link target; parentheses would end a Markdown link.</summary>
    private static string Link(string file) =>
        new Uri(file).AbsoluteUri.Replace("(", "%28", StringComparison.Ordinal).Replace(")", "%29", StringComparison.Ordinal);

    /// <summary>Findings of the saved review with the code around each line; the finding line is marked with
    /// <c>&gt;&gt;</c>. Posts nothing.</summary>
    private static int Show(ReviewService review, Dictionary<string, string> options, TextWriter output)
    {
        var id = PullRequest(options);
        var saved = review.Load(id);
        var findings = options.ContainsKey("--finding") ? Selected(saved, options) : saved.Findings;
        var context = options.TryGetValue("--context", out var c)
            ? int.TryParse(c, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= 50 ? n : throw new ArgumentException("--context expects a whole number from 0 to 50")
            : 3;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"PR {saved.PullRequest} {saved.Title} · {findings.Count} findings · rules {string.Join(", ", saved.Rules)} · nothing is posted"));
        foreach (var excerpt in review.Excerpts(saved, findings, context, options.GetValueOrDefault("--cache")))
        {
            var finding = excerpt.Finding;
            output.WriteLine();
            output.WriteLine("### " + Reviewer.Line(finding));
            if (!string.IsNullOrWhiteSpace(finding.Fix))
            {
                output.WriteLine("Fix: " + finding.Fix);
            }

            if (finding.CodeWarning is { } warning)
            {
                output.WriteLine("Note: " + warning);
            }

            if (excerpt.NotInPullRequest)
            {
                output.WriteLine($"(file {finding.File} is not in the pull request)");
                continue;
            }

            if (finding.File is null)
            {
                continue;
            }

            output.WriteLine("```");
            foreach (var line in excerpt.Lines)
            {
                output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{(line.Marked ? ">>" : "  ")} {line.Number,4} | {line.Text}"));
            }

            output.WriteLine("```");
        }

        return 0;
    }

    /// <summary>The findings with one cause (change add-finding-groups): "Group: 1, 3, 4 · cause".</summary>
    private static void WriteGroups(ReviewResult review, TextWriter output)
    {
        foreach (var group in review.Groups ?? [])
        {
            output.WriteLine("Group: " + string.Join(", ", group.Members.Select(m => m.ToString(CultureInfo.InvariantCulture))) + " · " + group.Cause);
        }

        if (review.Groups is { Count: > 0 })
        {
            output.WriteLine("The findings of a group are decided and posted as one.");
        }

        if (review.Grouping?.Problem is { } problem)
        {
            output.WriteLine("Note: " + problem);
        }
    }

    /// <summary><c>yaar review group &lt;rules&gt; --repo &lt;url&gt; [--pr &lt;id&gt;] [--yes]</c>: groups the findings of saved reviews
    /// without running a rule (change add-finding-groups, D13). Says what it costs; the calls are made with <c>--yes</c> only.</summary>
    private static int Group(ReviewService review, string root, Dictionary<string, string> options, TextWriter output)
    {
        var (pullRequests, cost) = review.Ungrouped(root, options.ContainsKey("--pr") ? [PullRequest(options)] : null, options.GetValueOrDefault("--models-file"));
        if (pullRequests.Count == 0)
        {
            output.WriteLine("Nothing to group: the saved reviews are grouped, have fewer than two findings, or grouping is switched off in yaar.json.");
            return 0;
        }

        output.WriteLine(FindingGroupService.ReviewsText(pullRequests.Count) + " to group · " + cost.Text + " · no rule runs again");
        if (cost.Calls > 0 && !options.ContainsKey("--yes"))
        {
            output.WriteLine("Run it with --yes.");
            return 0;
        }

        var run = new ReviewRunOptions(options.GetValueOrDefault("--models-file"), StatsFolder: options.GetValueOrDefault("--stats"));
        output.WriteLine(FindingGroupService.Summary(review.GroupSaved(root, pullRequests, run, SetupCommand.FullVersion)));
        return 0;
    }

    /// <summary>A problem the rule did not find becomes a bad case of the pull request.</summary>
    private static int Missed(ReviewService review, string root, Dictionary<string, string> options, TextWriter output)
    {
        var id = PullRequest(options);
        var ruleId = options.GetValueOrDefault("--rule") ?? throw new ArgumentException("--rule expects the id of the rule that missed it");
        var file = options.GetValueOrDefault("--file") ?? throw new ArgumentException("--file expects the path of the file in the pull request");
        int? line = options.TryGetValue("--line", out var text)
            ? int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 ? n : throw new ArgumentException("--line expects a line number")
            : null;
        WriteAdded(review.Missed(root, id, ruleId, file, line, options.GetValueOrDefault("--comment")), output);
        return 0;
    }

    /// <summary>Posts the chosen findings through the workflow of every client (change unify-finding-decisions): a comment that is
    /// there is not posted again, and the decision is kept for the manager on this computer.</summary>
    private static int Apply(ReviewService review, Dictionary<string, string> options, TextWriter output)
    {
        var saved = review.Load(PullRequest(options));
        var chosen = Selected(saved, options).Select(f => f.Number).ToList();
        var decisions = review.Decisions();
        // The number of any place stands for its whole group (change add-finding-groups).
        var items = decisions.Items(saved).SelectMany(i => i.All.Select(place => (place.Finding.Number, Item: i))).ToDictionary(i => i.Number, i => i.Item);
        foreach (var item in chosen.Select(number => items[number]).Distinct(ReferenceEqualityComparer.Instance).Cast<QueueItem>())
        {
            var outcome = decisions.Decide(item, TriageDecision.Post, options.GetValueOrDefault("--reason"));
            output.WriteLine((outcome.Posted ? "Posted " : string.Create(CultureInfo.InvariantCulture, $"Already on pull request {saved.PullRequest}: ")) + Reviewer.Line(item.Finding));
            if (outcome is { Posted: true, Before: not null })
            {
                output.WriteLine(outcome.Text);
            }
        }

        return 0;
    }

    private static int FalsePositive(ReviewService review, string root, Dictionary<string, string> options, TextWriter output)
    {
        foreach (var added in review.FalsePositive(root, PullRequest(options), Numbers(options), options.GetValueOrDefault("--reason")))
        {
            WriteAdded(added, output);
        }

        return 0;
    }

    private static void WriteAdded(AddedCase added, TextWriter output) =>
        output.WriteLine($"Added '{added.Name}' to {added.RuleId} in {added.File}; measure the rule again.");

    private static int PullRequest(Dictionary<string, string> options) =>
        options.TryGetValue("--pr", out var text) && int.TryParse(text.TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : throw new ArgumentException("--pr expects a pull request number");

    private static IReadOnlyList<ReviewFinding> Selected(ReviewResult review, Dictionary<string, string> options) =>
        ReviewService.SelectFindings(review, Numbers(options));

    private static string[] Numbers(Dictionary<string, string> options) =>
        options.GetValueOrDefault("--finding")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? throw new ArgumentException("--finding expects finding numbers, e.g. --finding 1,3");

    private static string Branch(string gitRef) =>
        gitRef.StartsWith("refs/heads/", StringComparison.Ordinal) ? gitRef["refs/heads/".Length..] : gitRef;
}
