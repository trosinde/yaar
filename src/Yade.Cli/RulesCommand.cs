using Yade.Application;
using Yade.Core.Docs;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary><c>yade rules examples|wiki</c>: examples in the rule files and the wiki pages of the rules (changes
/// add-rule-examples, add-rule-wiki).</summary>
internal static class RulesCommand
{
    /// <summary><c>yade rules examples &lt;root&gt; [&lt;rule-id&gt;]</c>: writes <c>## Examples</c> from the synthetic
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
                    ExamplesOutcome.MissingBad => $"{result.RuleId}  no synthetic bad case with code; add one with yade gym add-case --expect finding",
                    ExamplesOutcome.MissingGood => $"{result.RuleId}  no synthetic good case with code; add one with yade gym add-case --expect clean",
                    _ => $"{result.RuleId}  no synthetic cases with code; add a bad and a good one with yade gym add-case",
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

    /// <summary><c>yade rules wiki &lt;root&gt; [--publish [--page-url &lt;url&gt;]]</c>: one page per rule and the index into the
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
            output.WriteLine("usage: yade rules wiki <root> [--publish [--page-url <url with {id}>]]");
            return 1;
        }

        if (publish)
        {
            return Publish(root, pageUrl, output, new YadeEnvironment(environment, store, handler));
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

    private static int Publish(string root, string? pageUrl, TextWriter output, YadeEnvironment environment)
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

    /// <summary><c>yade rules template &lt;root&gt; [--write | --publish]</c>: the rule template and the category
    /// instructions in <c>templates/</c> (change add-rule-templates). Without a flag it only shows what would change.</summary>
    public static int Template(string root, IReadOnlyList<string> flags, TextWriter output, Func<string, string?> environment,
        IKeyStore? store = null, HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(output);
        if (flags.Count > 1 || flags.Any(f => f is not ("--write" or "--publish")))
        {
            output.WriteLine("usage: yade rules template <root> [--write | --publish]");
            return 1;
        }

        try
        {
            TemplateResult result;
            TemplatePublishResult? published = null;
            if (flags.Contains("--publish"))
            {
                published = RuleTemplateService.Publish(new YadeEnvironment(environment, store, handler), root);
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
}
