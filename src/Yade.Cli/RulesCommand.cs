using Yade.Application;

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

    /// <summary><c>yade rules wiki &lt;root&gt;</c>: one page per rule and the index into the wiki folder.</summary>
    public static int Wiki(string root, TextWriter output)
    {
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
}
