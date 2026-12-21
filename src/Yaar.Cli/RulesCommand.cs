using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Docs;
using Yaar.Core.Models;

namespace Yaar.Cli;

/// <summary><c>yaar rules examples|wiki</c>: examples in the rule files and the wiki pages of the rules (changes
/// add-rule-examples, add-rule-wiki).</summary>
internal static class RulesCommand
{
    /// <summary><c>yaar rules examples &lt;root&gt; [&lt;rule-id&gt;]</c>: writes <c>## Examples</c> from the synthetic
    /// cases. Exit code 1 when a rule lacks a synthetic bad or good case.</summary>
    public static int Examples(string root, string? ruleId, TextWriter output)
    {
        try
        {
            var results = RuleDocsService.WriteExamples(root, ruleId);
            foreach (var result in results)
            {
                output.WriteLine(result.Outcome switch
                {
                    ExamplesOutcome.Written => $"{result.RuleId}  examples written ({result.Bad} / {result.Good})  {result.RuleFile}",
                    ExamplesOutcome.Unchanged => $"{result.RuleId}  examples up to date",
                    ExamplesOutcome.MissingBad => $"{result.RuleId}  no synthetic bad case with code; add one with yaar gym add-case --expect finding",
                    ExamplesOutcome.MissingGood => $"{result.RuleId}  no synthetic good case with code; add one with yaar gym add-case --expect clean",
                    _ => $"{result.RuleId}  no synthetic cases with code; add a bad and a good one with yaar gym add-case",
                });
            }

            var missing = results.Count(r => r.Outcome is ExamplesOutcome.MissingBad or ExamplesOutcome.MissingGood or ExamplesOutcome.MissingBoth);
            var written = results.Count(r => r.Outcome == ExamplesOutcome.Written);
            output.WriteLine($"{written} written, {results.Count - written - missing} up to date, {missing} without examples. Rule files are not committed.");
            return missing == 0 ? 0 : 1;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary><c>yaar rules wiki &lt;root&gt; [--publish [--page-url &lt;url&gt;]]</c>: one page per rule and the index into the
    /// wiki folder; with <c>--publish</c> also the link template, a commit and a push (change add-wiki-publish).</summary>
    public static int Wiki(string root, IReadOnlyList<string> flags, TextWriter output, Func<string, string?> environment,
        IKeyStore? store = null, HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(flags);
        var publish = flags.Contains("--publish");
        var index = flags.ToList().IndexOf("--page-url");
        string? pageUrl = index >= 0 && index + 1 < flags.Count ? flags[index + 1] : null;
        if (flags.Except(["--publish", "--page-url"]).Any(f => f != pageUrl) || (index >= 0 && (pageUrl is null || !publish)))
        {
            output.WriteLine("usage: yaar rules wiki <root> [--publish [--page-url <url with {id}>]]");
            return 1;
        }

        if (publish)
        {
            return Publish(root, pageUrl, output, new YaarEnvironment(environment, store, handler));
        }

        try
        {
            var result = RuleDocsService.WriteWiki(root);
            foreach (var page in result.Written)
            {
                output.WriteLine("written  " + page);
            }

            foreach (var page in result.Removed)
            {
                output.WriteLine("removed  " + page);
            }

            output.WriteLine($"{result.Written.Count} written, {result.Unchanged} unchanged, {result.Removed.Count} removed in {result.Folder}. Not committed.");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int Publish(string root, string? pageUrl, TextWriter output, YaarEnvironment environment)
    {
        try
        {
            var result = RuleDocsService.PublishWiki(environment, root, pageUrl);
            output.WriteLine($"{result.Pages.Written.Count} written, {result.Pages.Unchanged} unchanged, {result.Pages.Removed.Count} removed in {result.Pages.Folder}.");
            output.WriteLine(result.Link switch
            {
                WikiLink.Found => "Link template from the code wiki: " + result.PageUrl,
                WikiLink.Given => "Link template set: " + result.PageUrl,
                WikiLink.Kept => "Link template kept: " + result.PageUrl,
                _ => "No link template yet: " + result.Hint,
            });
            output.WriteLine(result.Committed is null ? "Nothing to commit." : "Committed " + result.Committed + ".");
            output.WriteLine(result.Pushed + ".");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary><c>yaar rules template &lt;root&gt; [--write | --publish]</c>: the rule template and the category
    /// instructions in <c>templates/</c> (change add-rule-templates). Without a flag it only shows what would change.</summary>
    public static int Template(string root, IReadOnlyList<string> flags, TextWriter output, Func<string, string?> environment,
        IKeyStore? store = null, HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(output);
        if (flags.Count > 1 || flags.Any(f => f is not ("--write" or "--publish")))
        {
            output.WriteLine("usage: yaar rules template <root> [--write | --publish]");
            return 1;
        }

        try
        {
            TemplateResult result;
            TemplatePublishResult? published = null;
            if (flags.Contains("--publish"))
            {
                published = RuleTemplateService.Publish(new YaarEnvironment(environment, store, handler), root);
                result = published.Templates;
            }
            else
            {
                result = flags.Contains("--write") ? RuleTemplateService.Write(root) : RuleTemplateService.Plan(root);
            }

            var done = flags.Count > 0;
            output.WriteLine(result.RuleChanged
                ? $"{result.RuleFile}  {(done ? "updated" : "would be updated")} to the current rule format{(result.OwnKept ? ", own text kept" : "")}"
                : $"{result.RuleFile}  up to date");
            if (result.Backup is not null)
            {
                output.WriteLine($"{result.Backup}  {(done ? "keeps" : "would keep")} the hand-written template (no own markers)");
            }

            foreach (var category in result.CategoriesAdded)
            {
                output.WriteLine($"{RuleTemplates.Folder}/{RuleTemplates.CategoriesFile}  {(done ? "section added" : "section would be added")}: {category}");
            }

            output.WriteLine(result.WithoutInstructions.Count == 0
                ? "Every category has instructions."
                : "Categories without instructions: " + string.Join(", ", result.WithoutInstructions));
            output.WriteLine(published is not null
                ? (published.Committed is null ? "Nothing to commit. " : "Committed " + published.Committed + ". ") + published.Pushed + "."
                : done ? "Not committed." : "Nothing written; --write writes, --publish also commits and pushes.");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    internal const string DiscoverUsage =
        "usage: yaar rules discover reviewers <root> --repo <url> [--target-branch <branch>] [--from <yyyy-mm-dd>] [--to <yyyy-mm-dd>]\n"
        + "       yaar rules discover collect <root> --repo <url> [--target-branch <branch>] [--from <yyyy-mm-dd>] [--to <yyyy-mm-dd>] [--reviewers <id,id>] [--since-last]\n"
        + "       yaar rules discover analyze <root> --repo <url> [--yes]\n"
        + "       yaar rules discover candidates <root> --repo <url>\n"
        + "       yaar rules discover create|cases|skip <root> --repo <url> --candidates <c1,c2>";

    /// <summary>Actions of the analysis without OpenCode (change add-comment-analysis).</summary>
    private static readonly string[] AnalysisActions = ["analyze", "candidates", "create", "cases", "skip"];

    /// <summary><c>yaar rules discover reviewers|collect</c> (change add-rule-discovery, decision 66). <c>reviewers</c> lists
    /// everyone who opened a review thread in the completed pull requests of the period, alphabetical and without counts;
    /// <c>collect</c> keeps the threads of the people in <c>discovery.reviewers</c> of <c>yaar.json</c> (or
    /// <c>--reviewers</c>) in a local file and estimates reading them. Default period: the last twelve months.</summary>
    public static int Discover(string action, string root, IReadOnlyList<string> flags, TextWriter output, Func<string, string?> environment,
        IKeyStore? store = null, HttpMessageHandler? handler = null, DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(output);
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        var sinceLast = false;
        var yes = false;
        for (var i = 0; i < flags.Count; i++)
        {
            if (flags[i] == "--since-last" && action == "collect")
            {
                sinceLast = true;
            }
            else if (flags[i] == "--yes" && action == "analyze")
            {
                yes = true;
            }
            else if (flags[i] is "--repo" or "--target-branch" or "--from" or "--to" or "--name" || (flags[i] == "--reviewers" && action == "collect")
                || (flags[i] == "--candidates" && action is "create" or "cases" or "skip"))
            {
                if (i + 1 >= flags.Count)
                {
                    output.WriteLine(DiscoverUsage);
                    return 1;
                }

                options[flags[i]] = flags[++i];
            }
            else
            {
                output.WriteLine(DiscoverUsage);
                return 1;
            }
        }

        if ((action is not ("reviewers" or "collect") && !AnalysisActions.Contains(action)) || !options.TryGetValue("--repo", out var repo))
        {
            output.WriteLine(DiscoverUsage);
            return 1;
        }

        var to = now ?? DateTimeOffset.Now;
        if (!Date(options, "--to", ref to, output))
        {
            return 1;
        }

        var from = DiscoveryService.Start(to);
        if (!Date(options, "--from", ref from, output))
        {
            return 1;
        }

        var name = options.TryGetValue("--name", out var given) ? given : repo.TrimEnd('/').Split('/')[^1];
        var project = new Project(name, repo, root, options.GetValueOrDefault("--target-branch"));
        if (AnalysisActions.Contains(action))
        {
            return Analysis(action, project, options, yes, output, new YaarEnvironment(environment, store, handler), to);
        }

        var discovery = new DiscoveryService(new YaarEnvironment(environment, store, handler));
        try
        {
            if (action == "reviewers")
            {
                var scan = discovery.Reviewers(project, from, to);
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{scan.Reviewers.Count} people opened review threads in {scan.PullRequests} completed pull requests ({Day(from)} to {Day(to)}):"));
                var chosen = DiscoveryService.Chosen(root).Select(r => r.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var reviewer in scan.Reviewers)
                {
                    output.WriteLine($"  {(chosen.Contains(reviewer.Id) ? "[x]" : "[ ]")} {reviewer.Name}  <{reviewer.Id}>");
                }

                foreach (var missing in DiscoveryService.Chosen(root).Where(c => !scan.Reviewers.Any(r => r.Id.Equals(c.Id, StringComparison.OrdinalIgnoreCase))))
                {
                    output.WriteLine($"  [x] {missing.Name}  <{missing.Id}>  not found in this period");
                }

                output.WriteLine("[x] = chosen in yaar.json (discovery.reviewers). Choose in the manager: Train › New rules.");
                return 0;
            }

            IReadOnlyList<DiscoveryReviewer>? reviewers = options.TryGetValue("--reviewers", out var list)
                ? [.. list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(id => new DiscoveryReviewer(id, id))]
                : null;
            var result = discovery.Collect(project, from, to, reviewers, sinceLast);
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{result.PullRequests} completed pull requests ({Day(result.From)} to {Day(result.To)}), {result.Threads} threads read, {result.Kept} review comments kept ({result.New} new)."));
            output.WriteLine("Saved locally: " + result.File + " (comment texts never go into a repository).");
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Reading them: about {result.Tokens} tokens")
                + (result.Model is null ? "." : result.Usd is { } usd ? string.Create(CultureInfo.InvariantCulture, $" with {result.Model}, about {usd:0.000} USD.") : $" with {result.Model} (no price in models.json)."));
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or HttpRequestException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary><c>analyze</c> shows the estimate and reads the comments with <c>--yes</c>; <c>candidates</c> shows the last
    /// analysis; <c>create</c>, <c>cases</c> and <c>skip</c> act on the candidates named in <c>--candidates</c>.</summary>
    private static int Analysis(string action, Project project, Dictionary<string, string> options, bool yes, TextWriter output,
        YaarEnvironment environment, DateTimeOffset now)
    {
        var analysis = new CommentAnalysisService(environment);
        var today = DateOnly.FromDateTime(now.Date);
        string[] keys = options.TryGetValue("--candidates", out var list)
            ? list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];
        if (action is "create" or "cases" or "skip" && keys.Length == 0)
        {
            output.WriteLine(DiscoverUsage);
            return 1;
        }

        try
        {
            switch (action)
            {
                case "analyze":
                    var estimate = analysis.Estimate(project);
                    if (estimate.Comments == 0)
                    {
                        output.WriteLine("No review comments collected yet; run yaar rules discover collect first.");
                        return 1;
                    }

                    output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"{estimate.Comments} collected review comments, read with {estimate.Model ?? "no default model"}: {estimate.Cost.Text}."));
                    if (!yes)
                    {
                        output.WriteLine("Add --yes to read them.");
                        return 0;
                    }

                    var result = analysis.Analyze(project, now);
                    output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"{result.Problems} of {result.Comments} comments name a problem; {result.Calls} model calls")
                        + (result.CostUsd is { } usd ? string.Create(CultureInfo.InvariantCulture, $", {usd:0.00} USD.") : "."));
                    WriteCandidates(result, output);
                    return 0;
                case "candidates":
                    if (analysis.Load(project) is not { } last)
                    {
                        output.WriteLine("No analysis yet; run yaar rules discover analyze --yes.");
                        return 1;
                    }

                    WriteCandidates(last, output);
                    return 0;
                case "create":
                    var drafts = analysis.CreateDrafts(project, keys, today);
                    foreach (var draft in drafts.Drafts)
                    {
                        output.WriteLine($"{draft.Candidate}  {draft.RuleId}  {draft.RuleFile}  (draft, one bad and one good case)");
                    }

                    foreach (var problem in drafts.Problems)
                    {
                        output.WriteLine("not created: " + problem);
                    }

                    if (drafts.Drafts.Count > 0)
                    {
                        output.WriteLine("Measure each draft with the gym, cheapest model first: "
                            + string.Join("; ", drafts.Drafts.Select(d => $"yaar gym measure {project.Rules} {d.RuleId}")));
                    }

                    return drafts.Problems.Count == 0 ? 0 : 1;
                case "cases":
                    var cases = analysis.AddAsCases(project, keys, today);
                    foreach (var added in cases.Cases)
                    {
                        output.WriteLine($"{added.RuleId}  case added: {added.Name}");
                    }

                    foreach (var problem in cases.Problems)
                    {
                        output.WriteLine("not added: " + problem);
                    }

                    return cases.Problems.Count == 0 ? 0 : 1;
                default:
                    foreach (var title in analysis.Skip(project, keys, today))
                    {
                        output.WriteLine($"skipped: {title} (noted in {CommentAnalysisService.SkippedFile})");
                    }

                    return 0;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or HttpRequestException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static void WriteCandidates(CommentAnalysis analysis, TextWriter output)
    {
        if (analysis.Candidates.Count == 0)
        {
            output.WriteLine("No candidates.");
            return;
        }

        foreach (var (kind, heading) in new[] { (CandidateKind.New, "New rules"), (CandidateKind.Covered, "Covered by a rule"), (CandidateKind.Rare, "Single comments") })
        {
            var rows = analysis.Of(kind).ToList();
            if (rows.Count == 0)
            {
                continue;
            }

            output.WriteLine(heading + ":");
            foreach (var row in rows)
            {
                var covered = (row.CoveredBy is null ? "" : " → " + row.CoveredBy) + (row.BetterTool is null ? "" : " · better: " + row.BetterTool);
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"  {row.Key,-4} {row.Title} ({row.Category}, {row.Level}) · {row.Comments.Count} comments in {row.PullRequests} pull requests, {row.Fixed} fixed{covered}"));
            }
        }

        if (analysis.Skipped > 0)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{analysis.Skipped} candidates skipped before are left out ({CommentAnalysisService.SkippedFile})."));
        }

        output.WriteLine("Next: create <keys> writes draft rules, cases <keys> adds covered ones as cases, skip <keys> leaves them out.");
    }

    internal const string ImproveUsage =
        "usage: yaar rules improve <root> <rule-id> [--case-only] [--yes]\n"
        + "       yaar rules improve <root> <rule-id> --show | --accept | --reject";

    /// <summary><c>yaar rules improve</c> (change add-rule-improve, decision 118): without a flag the estimate of one proposal,
    /// with <c>--yes</c> the proposal (diagnosis, diff, case); <c>--accept</c> writes it, <c>--reject</c> drops it,
    /// <c>--show</c> prints the open one. Without OpenCode.</summary>
    public static int Improve(string root, string ruleId, IReadOnlyList<string> flags, TextWriter output, Func<string, string?> environment,
        IKeyStore? store = null, HttpMessageHandler? handler = null, DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(output);
        string[] known = ["--case-only", "--yes", "--show", "--accept", "--reject"];
        if (flags.Any(f => !known.Contains(f)) || flags.Count(f => f is "--show" or "--accept" or "--reject") > 1)
        {
            output.WriteLine(ImproveUsage);
            return 1;
        }

        var improve = new RuleImproveService(new YaarEnvironment(environment, store, handler));
        var time = now ?? DateTimeOffset.Now;
        try
        {
            if (flags.Contains("--accept"))
            {
                var accepted = improve.Accept(root, ruleId, DateOnly.FromDateTime(time.Date));
                output.WriteLine(accepted.Record);
                output.WriteLine($"Measure again: yaar gym measure {root} {ruleId}");
                return 0;
            }

            if (flags.Contains("--reject"))
            {
                improve.Reject(root, ruleId);
                output.WriteLine($"{ruleId}: proposal dropped, nothing changed.");
                return 0;
            }

            if (flags.Contains("--show"))
            {
                if (improve.Proposal(root, ruleId) is not { } open)
                {
                    output.WriteLine($"{ruleId}: no open proposal.");
                    return 1;
                }

                WriteProposal(open, output);
                return 0;
            }

            var round = RuleImproveService.NextRound(root, ruleId);
            if (round > RuleImproveService.MaxRounds)
            {
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{ruleId}: {RuleImproveService.MaxRounds} rounds done; decide yourself – go on with the skill yaar-gym-improve, change the cases or retire the rule."));
                return 1;
            }

            var estimate = improve.Estimate(root, ruleId);
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Improve {ruleId}, round {round} of {RuleImproveService.MaxRounds}: {estimate.Text}."));
            if (!flags.Contains("--yes"))
            {
                output.WriteLine("Add --yes to ask the model.");
                return 0;
            }

            WriteProposal(improve.Diagnose(root, ruleId, flags.Contains("--case-only"), time), output);
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or HttpRequestException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static void WriteProposal(ImproveProposal proposal, TextWriter output)
    {
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{proposal.RuleId} round {proposal.Round}: {proposal.Step}"));
        if (proposal.Evidence.Length > 0)
        {
            output.WriteLine("Shown by: " + proposal.Evidence);
        }

        if (proposal.Summary.Length > 0)
        {
            output.WriteLine(proposal.Summary);
        }

        if (proposal.Diff.Length > 0)
        {
            output.WriteLine();
            output.Write(proposal.Diff);
        }

        if (proposal.Case is { } proposed)
        {
            output.WriteLine();
            output.WriteLine($"Case \"{proposed.Name}\" (expect {(proposed.Expect == Yaar.Core.Gym.Expectation.Finding ? "finding" : "clean")}, {proposed.File}):");
            output.WriteLine(proposed.Code.TrimEnd('\n'));
        }

        output.WriteLine();
        output.WriteLine(proposal.HasChange
            ? "Next: --accept writes it (then measure again), --reject drops it, --case-only --yes goes to step 3."
            : "Nothing to change; --case-only --yes asks for a case, or decide yourself.");
    }

    private static bool Date(Dictionary<string, string> options, string name, ref DateTimeOffset value, TextWriter output)
    {
        if (!options.TryGetValue(name, out var text))
        {
            return true;
        }

        if (DateTimeOffset.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var parsed))
        {
            value = name == "--to" ? parsed.AddDays(1).AddTicks(-1) : parsed;
            return true;
        }

        output.WriteLine($"error: {name}: expected a date like 2026-12-31");
        return false;
    }

    private static string Day(DateTimeOffset value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
