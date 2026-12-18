using Yade.Core;
using Yade.Core.Docs;
using Yade.Core.Gym;

namespace Yade.Application;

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

    /// <summary>Writes one page per rule (not deprecated) and the index into the wiki folder of <c>yade.json</c>;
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

                if (!current.StartsWith(RuleWiki.Marker, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"{file} was not generated by yade; move it away or delete it");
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
                if (!pages.ContainsKey(relative) && File.ReadLines(file).FirstOrDefault() == RuleWiki.Marker)
                {
                    File.Delete(file);
                    removed.Add(relative);
                }
            }
        }

        return new WikiResult(folder, written, unchanged, removed);
    }
}
