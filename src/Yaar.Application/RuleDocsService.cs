using System.Text.Json;
using System.Text.Json.Nodes;
using Yaar.Core;
using Yaar.Core.Docs;
using Yaar.Core.Gym;
using Yaar.Core.Review;

namespace Yaar.Application;

/// <summary>What happened to the examples of one rule.</summary>
public enum ExamplesOutcome
{
    Written,
    Unchanged,

    /// <summary>No synthetic bad case (dry run with code) to copy.</summary>
    MissingBad,

    /// <summary>No synthetic good case (dry run with code) to copy.</summary>
    MissingGood,

    /// <summary>Neither a synthetic bad nor a good case.</summary>
    MissingBoth,
}

/// <summary>The examples of one rule and the cases they come from.</summary>
public sealed record RuleExamplesResult(string RuleId, string RuleFile, ExamplesOutcome Outcome, string? Bad, string? Good);

/// <summary>Result of <c>rules wiki</c>: pages written, unchanged and removed, below <paramref name="Folder"/>.</summary>
public sealed record WikiResult(string Folder, IReadOnlyList<string> Written, int Unchanged, IReadOnlyList<string> Removed);

/// <summary>Documentation of the rules: examples in the rule files (decision 44) and the wiki pages (decision 45).</summary>
public static class RuleDocsService
{
    /// <summary>Writes <c>## Examples</c> into the rule from its first synthetic bad and good case; with
    /// <paramref name="ruleId"/> null into every rule that is not deprecated. A rule without both cases keeps its file.</summary>
    public static IReadOnlyList<RuleExamplesResult> WriteExamples(string root, string? ruleId)
    {
        var loaded = RuleLoader.Load(root);
        var expected = ExpectedFindings.Load(root);
        if (expected.Errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join("; ", expected.Errors.Select(e => e.ToString())));
        }

        var rules = ruleId is null
            ? loaded.Rules.Where(r => r.Status != RuleStatus.Deprecated).OrderBy(r => r.Id, StringComparer.Ordinal).ToList()
            : new List<Rule> { loaded.Rules.FirstOrDefault(r => r.Id == ruleId) ?? throw new InvalidOperationException($"rule '{ruleId}' not found or invalid") };
        return rules.Select(rule => Write(root, rule, expected.For(rule.Id))).ToList();
    }

    /// <summary>Rules of <paramref name="examples"/> that have no examples, with the reason, as "API-001 (no good case
    /// with code)".</summary>
    public static IReadOnlyList<string> WithoutExamples(IEnumerable<RuleExamplesResult> examples) =>
        [.. examples.Where(e => e.Outcome is ExamplesOutcome.MissingBad or ExamplesOutcome.MissingGood or ExamplesOutcome.MissingBoth)
            .Select(e => e.RuleId + " (" + MissingReason(e.Outcome) + ")")];

    /// <summary>"no bad case with code", "no good case with code" or "no synthetic case with code".</summary>
    public static string MissingReason(ExamplesOutcome outcome) => outcome switch
    {
        ExamplesOutcome.MissingBad => "no bad case with code",
        ExamplesOutcome.MissingGood => "no good case with code",
        ExamplesOutcome.MissingBoth => "no synthetic case with code",
        _ => "",
    };

    /// <summary>Writes the examples of one rule; the file is restored when the rule no longer loads afterwards.</summary>
    private static RuleExamplesResult Write(string root, Rule rule, IReadOnlyList<TestCase> cases)
    {
        var (bad, good) = RuleExamples.Pick(cases);
        if (bad is null || good is null)
        {
            var missing = bad is null && good is null ? ExamplesOutcome.MissingBoth : bad is null ? ExamplesOutcome.MissingBad : ExamplesOutcome.MissingGood;
            return new RuleExamplesResult(rule.Id, rule.RelativePath, missing, bad?.Name, good?.Name);
        }

        var file = Path.Join(root, rule.RelativePath);
        var original = File.ReadAllText(file);
        var changed = RuleExamples.Write(original, RuleExamples.Render(bad, good));
        if (changed == original)
        {
            return new RuleExamplesResult(rule.Id, rule.RelativePath, ExamplesOutcome.Unchanged, bad.Name, good.Name);
        }

        File.WriteAllText(file, changed);
        var reloaded = RuleLoader.Load(root);
        if (!reloaded.Rules.Any(r => r.Id == rule.Id))
        {
            File.WriteAllText(file, original);
            throw new InvalidOperationException($"{rule.RelativePath}: the rule did not load with the examples; it was restored: "
                + string.Join("; ", reloaded.Errors.Where(e => e.File == rule.RelativePath)));
        }

        return new RuleExamplesResult(rule.Id, rule.RelativePath, ExamplesOutcome.Written, bad.Name, good.Name);
    }

    /// <summary>The wiki page of one rule as it would be written, and its address when the wiki is published.</summary>
    public static (string Text, string? Url) Page(string root, Rule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var config = RuleConfigFile.Load(root);
        return (RuleWiki.Page(rule, config), config.Wiki.UrlOf(rule));
    }

    /// <summary>Writes one page per rule (not deprecated) and the index into the wiki folder of <c>yaar.json</c>;
    /// removes generated pages of rules that are gone. Pages without the generator's marker are never touched.</summary>
    public static WikiResult WriteWiki(string root)
    {
        var loaded = RuleLoader.Load(root);
        var folder = Path.GetFullPath(Path.Join(root, loaded.Config.Wiki.Folder));
        var rootFull = Path.GetFullPath(root);
        if (!folder.StartsWith(rootFull.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"wiki folder {loaded.Config.Wiki.Folder} is not below {root}");
        }

        var rules = loaded.Rules.Where(r => r.Status != RuleStatus.Deprecated).ToList();
        var pages = rules.ToDictionary(r => RuleWiki.PathOf(r), r => RuleWiki.Page(r, loaded.Config), StringComparer.Ordinal);
        pages[RuleWiki.IndexPage] = RuleWiki.Index(rules, loaded.Config);
        var written = new List<string>();
        var unchanged = 0;
        foreach (var (relative, content) in pages.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var file = Path.Join(folder, relative);
            if (File.Exists(file))
            {
                var current = File.ReadAllText(file);
                if (current.Replace("\r\n", "\n", StringComparison.Ordinal) == content)
                {
                    unchanged++;
                    continue;
                }

                if (!RuleWiki.IsGenerated(current))
                {
                    throw new InvalidOperationException($"{file} was not generated by yaar; move it away or delete it");
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, content);
            written.Add(relative);
        }

        var removed = new List<string>();
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList())
            {
                var relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
                if (!pages.ContainsKey(relative) && RuleWiki.IsGenerated(File.ReadLines(file).FirstOrDefault()))
                {
                    File.Delete(file);
                    removed.Add(relative);
                }
            }
        }

        return new WikiResult(folder, written, unchanged, removed);
    }

    private static readonly JsonSerializerOptions ConfigJson = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Commit message of <see cref="PublishWiki"/>.</summary>
    public const string PublishMessage = "Examples and wiki pages of the rules (yaar rules wiki --publish)";

    /// <summary>Writes the examples of every rule (decision 44) and the wiki pages, sets <c>wiki.pageUrl</c> in <c>yaar.json</c> when it is missing (from
    /// <paramref name="pageUrl"/>, or from the code wiki that Azure DevOps publishes from the wiki folder), commits the
    /// wiki folder, <c>yaar.json</c> and the rule files whose examples changed (decision 59) and pushes the branch as a fast-forward (change add-wiki-publish). Publishing the
    /// folder as a code wiki stays a one-time step in Azure DevOps; until then <see cref="WikiPublishResult.Hint"/> says
    /// how.</summary>
    public static WikiPublishResult PublishWiki(YaarEnvironment environment, string root, string? pageUrl)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var git = environment.Git;
        var repository = new RuleRepository(git);
        if (!repository.IsWorkTree(root))
        {
            throw new InvalidOperationException($"{root} is no git work tree; the wiki is published from the rule repository");
        }

        var branch = repository.CurrentBranch(root) ?? throw new InvalidOperationException($"{root} is on no branch; check out the rule branch first");
        var examples = WriteExamples(root, null);
        var pages = WriteWiki(root);
        var config = RuleLoader.Load(root).Config;
        var link = WikiLink.Kept;
        var url = config.Wiki.PageUrl;
        var spaces = config.Wiki.HyphensAsSpaces;
        string? hint = null;
        if (pageUrl is not null)
        {
            (link, url, spaces) = (WikiLink.Given, pageUrl.Trim(), false);
        }
        else if (url is null)
        {
            (link, url, spaces, hint) = FindCodeWiki(environment, root, config, branch);
        }
        else if (!spaces && FindWiki(environment, root).Settings.HyphensAsSpaces)
        {
            // An address written before YAAR knew how the wiki names its pages (change show-wiki-link-in-findings).
            spaces = true;
        }

        if (link is WikiLink.Given or WikiLink.Found || spaces != config.Wiki.HyphensAsSpaces)
        {
            SetPageUrl(root, url!, spaces);
        }

        var paths = new[] { config.Wiki.Folder, YaarConfig.NameIn(root) }
            .Concat(examples.Where(e => e.Outcome == ExamplesOutcome.Written).Select(e => e.RuleFile.Replace('\\', '/')))
            .ToArray();
        git.Check(root, ["add", "--", .. paths]);
        string? committed = null;
        if (!git.Run(root, ["diff", "--cached", "--quiet", "--", .. paths]).Succeeded)
        {
            git.Check(root, ["commit", "--quiet", "-m", PublishMessage, "--", .. paths]);
            committed = repository.Head(root);
        }

        var pushed = repository.Push(root, branch);
        return new WikiPublishResult(pages, url, link, committed, pushed, hint, examples);
    }

    /// <summary>The address of the rules' wiki pages as it is now, for the review (change show-wiki-link-in-findings): from
    /// <c>yaar.json</c>; else the code wiki that Azure DevOps publishes from the wiki folder; else the generated pages in the
    /// rule repository itself. Writes nothing. Without an address <see cref="WikiAddress.Problem"/> says why.</summary>
    public static WikiAddress FindWiki(YaarEnvironment environment, string root)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!Directory.Exists(root))
        {
            return new WikiAddress(WikiSettings.Default, "rule folder not found: " + root);
        }

        var config = RuleLoader.Load(root).Config;
        var known = config.Wiki;
        if (known.PageUrl is not null && (known.HyphensAsSpaces || !known.PageUrl.Contains("pagePath=", StringComparison.Ordinal)))
        {
            return new WikiAddress(known, null);
        }

        var branch = new RuleRepository(environment.Git).CurrentBranch(root) ?? "main";
        var (link, url, spaces, hint) = FindCodeWiki(environment, root, config, branch);
        if (known.PageUrl is not null)
        {
            return new WikiAddress(known with { HyphensAsSpaces = spaces }, null);
        }

        return link == WikiLink.Found ? new WikiAddress(known with { PageUrl = url, HyphensAsSpaces = spaces }, null)
            : RepositoryPages(environment, root, known.Folder, branch) is { } pages ? new WikiAddress(known with { PageUrl = pages }, null)
            : new WikiAddress(known, hint);
    }

    /// <summary>The generated pages as files in the Azure DevOps web page of the rule repository, rendered; null when there
    /// are none or the repository is elsewhere.</summary>
    private static string? RepositoryPages(YaarEnvironment environment, string root, string folder, string branch)
    {
        if (!File.Exists(Path.Join(root, folder, RuleWiki.IndexPage)))
        {
            return null;
        }

        try
        {
            var origin = environment.Git.Run(root, "remote", "get-url", "origin");
            return origin.Succeeded
                ? AzureDevOpsRepo.Parse(origin.Output.Trim()).GitUrl + "?path=/" + folder + "/{category}/{id}.md&version=GB" + Uri.EscapeDataString(branch) + "&_a=preview"
                : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static (WikiLink Link, string? Url, bool HyphensAsSpaces, string? Hint) FindCodeWiki(YaarEnvironment environment, string root, YaarConfig config, string branch)
    {
        var folder = config.Wiki.Folder;
        var origin = environment.Git.Run(root, "remote", "get-url", "origin");
        var publish = $"Publish it once in Azure DevOps: Overview › Wiki › Publish code as wiki, rule repository, branch {branch}, folder /{folder}; then run this again, or give the page address with --page-url.";
        if (!origin.Succeeded || origin.Output.Length == 0)
        {
            return (WikiLink.NotPublished, null, false, "The rule folder has no remote 'origin'. " + publish);
        }

        try
        {
            using var azure = environment.ConnectAzure();
            var host = azure.Host(origin.Output.Trim());
            if (host.CodeWikiAsync(folder).GetAwaiter().GetResult() is not { } found)
            {
                return (WikiLink.NotPublished, null, false, $"No code wiki of this repository covers the folder /{folder}. " + publish);
            }

            // Azure DevOps reads a hyphen in a file name as a space: DEMO-001.md is the page "DEMO 001". Ask the wiki
            // itself instead of trusting that, with the first generated page that has a hyphen.
            var sample = RuleLoader.Load(root).Rules.FirstOrDefault(r => RuleWiki.PathOf(r).Contains('-', StringComparison.Ordinal)
                && File.Exists(Path.Join(root, folder, RuleWiki.PathOf(r))));
            var spaces = sample is not null
                && host.WikiPageExistsAsync(found.Id, $"{found.PagePrefix}/{sample.Category}/{sample.Id}".Replace('-', ' ')).GetAwaiter().GetResult();
            return (WikiLink.Found, found.Url + (found.Url.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "pagePath=" + found.PagePrefix + "/{category}/{id}", spaces, null);
        }
        catch (ArgumentException)
        {
            return (WikiLink.NotPublished, null, false, "The rule repository is not in Azure DevOps; give the page address with --page-url.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            return (WikiLink.NotPublished, null, false, $"Azure DevOps could not be asked for the wiki ({ex.Message}). " + publish);
        }
    }

    /// <summary>Puts <paramref name="url"/> into <c>wiki.pageUrl</c> of <c>yaar.json</c>; restores the file when the
    /// value is not valid.</summary>
    private static void SetPageUrl(string root, string url, bool hyphensAsSpaces)
    {
        var file = YaarConfig.PathIn(root);
        var original = File.Exists(file) ? File.ReadAllText(file) : null;
        var json = original is null ? new JsonObject() : JsonNode.Parse(original)?.AsObject() ?? new JsonObject();
        if (json["wiki"] is not JsonObject wiki)
        {
            wiki = new JsonObject();
            json["wiki"] = wiki;
        }

        wiki["pageUrl"] = url;
        if (hyphensAsSpaces)
        {
            wiki["hyphensAsSpaces"] = true;
        }
        else
        {
            wiki.Remove("hyphensAsSpaces");
        }

        File.WriteAllText(file, json.ToJsonString(ConfigJson) + "\n");
        var errors = new List<RuleError>();
        YaarConfig.Load(root, errors);
        if (errors.Count > 0)
        {
            if (original is null)
            {
                File.Delete(file);
            }
            else
            {
                File.WriteAllText(file, original);
            }

            throw new ArgumentException(string.Join("; ", errors.Select(e => e.Message)));
        }
    }
}

/// <summary>The address of the rules' wiki pages (<see cref="WikiSettings.PageUrl"/> is null without one) and, then, why there
/// is none.</summary>
public sealed record WikiAddress(WikiSettings Settings, string? Problem);

/// <summary>Where <c>wiki.pageUrl</c> came from.</summary>
public enum WikiLink
{
    /// <summary>It was set already and stays.</summary>
    Kept,

    /// <summary>Given by the user.</summary>
    Given,

    /// <summary>From the code wiki Azure DevOps publishes from the wiki folder.</summary>
    Found,

    /// <summary>Not set: the folder is not published yet (or the repository is not in Azure DevOps).</summary>
    NotPublished,
}

/// <summary>Result of <see cref="RuleDocsService.PublishWiki"/>: the pages, the link template and where it came from,
/// the commit (null when nothing changed), git's push summary, when the link is missing, what to do, and the examples
/// written before the pages (also the rules that have none, with the reason).</summary>
public sealed record WikiPublishResult(WikiResult Pages, string? PageUrl, WikiLink Link, string? Committed, string Pushed, string? Hint,
    IReadOnlyList<RuleExamplesResult> Examples)
{
    /// <summary>Rules without examples, as "API-001 (no good case)".</summary>
    public IReadOnlyList<string> WithoutExamples => RuleDocsService.WithoutExamples(Examples);
}
