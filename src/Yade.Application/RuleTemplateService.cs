using Yade.Core;
using Yade.Core.Docs;

namespace Yade.Application;

/// <summary>What <see cref="RuleTemplateService"/> did or would do: the template file (relative to the rule root),
/// whether it changes, whether own text was kept, the copy of a hand-written template it replaces, the categories that
/// got an empty section and the categories of rules that have no instructions yet.</summary>
public sealed record TemplateResult(
    string RuleFile, bool RuleChanged, bool OwnKept, string? Backup, bool CategoriesChanged,
    IReadOnlyList<string> CategoriesAdded, IReadOnlyList<string> WithoutInstructions)
{
    public bool Changed => RuleChanged || CategoriesChanged;
}

/// <summary>Result of <see cref="RuleTemplateService.Publish"/>: the templates, the commit (null when nothing changed)
/// and git's push summary.</summary>
public sealed record TemplatePublishResult(TemplateResult Templates, string? Committed, string Pushed);

/// <summary>Rule template and category instructions in <c>templates/</c> of the rule repository (change
/// add-rule-templates, decision 60).</summary>
public static class RuleTemplateService
{
    public const string PublishMessage = "Rule template and category instructions (yade rules template --publish)";

    /// <summary>What an update would change; writes nothing.</summary>
    public static TemplateResult Plan(string root) => Run(root, write: false);

    /// <summary>Brings <c>templates/rule.md</c> to the current rule format (own text between the own markers stays; a
    /// hand-written template without them is kept as <c>&lt;name&gt;.previous.md</c>) and adds an empty section to
    /// <c>templates/categories.md</c> for every category of a rule that has none. Commits nothing.</summary>
    public static TemplateResult Write(string root) => Run(root, write: true);

    /// <summary>Categories of rules without instructions in <c>templates/categories.md</c>.</summary>
    public static IReadOnlyList<string> WithoutInstructions(string root) => Run(root, write: false).WithoutInstructions;

    /// <summary><see cref="Write"/>, then commits the templates folder and pushes the rule branch as a fast-forward.</summary>
    public static TemplatePublishResult Publish(YadeEnvironment environment, string root)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var git = environment.Git;
        var repository = new RuleRepository(git);
        if (!repository.IsWorkTree(root))
        {
            throw new InvalidOperationException($"{root} is no git work tree; the templates are published from the rule repository");
        }

        var branch = repository.CurrentBranch(root) ?? throw new InvalidOperationException($"{root} is on no branch; check out the rule branch first");
        var result = Write(root);
        string[] paths = [RuleTemplates.Folder];
        git.Check(root, ["add", "--", .. paths]);
        string? committed = null;
        if (!git.Run(root, ["diff", "--cached", "--quiet", "--", .. paths]).Succeeded)
        {
            git.Check(root, ["commit", "--quiet", "-m", PublishMessage, "--", .. paths]);
            committed = repository.Head(root);
        }

        return new TemplatePublishResult(result, committed, repository.Push(root, branch));
    }

    /// <summary>A warning when the rule template exists but no longer matches the current rule format, for
    /// <c>yade rules validate</c> (task 1.7); null without a template or when it is current. Never an error: rules stay valid.</summary>
    public static string? Outdated(string root)
    {
        if (!Directory.Exists(Path.Join(root, RuleTemplates.Folder)))
        {
            return null;
        }

        var name = TemplateName(Path.Join(root, RuleTemplates.Folder));
        if (!File.Exists(Path.Join(root, RuleTemplates.Folder, name)))
        {
            return null;
        }

        var plan = Plan(root);
        return plan.RuleChanged
            ? $"Warning: {plan.RuleFile} does not match the current rule format; run yade rules template --write (manager: Update template)."
            : null;
    }

    private static TemplateResult Run(string root, bool write)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        var loaded = RuleLoader.Load(root);
        var folder = Path.Join(root, RuleTemplates.Folder);

        var name = TemplateName(folder);
        var rulePath = Path.Join(folder, name);
        var current = File.Exists(rulePath) ? Normalize(File.ReadAllText(rulePath)) : null;
        var own = current is null ? "" : RuleTemplates.Own(current);
        var generated = RuleTemplates.Rule(loaded.Config, own ?? "");
        var ruleChanged = current != generated;
        var backup = current is not null && own is null && ruleChanged ? Path.GetFileNameWithoutExtension(name) + ".previous.md" : null;

        var categoriesPath = Path.Join(folder, RuleTemplates.CategoriesFile);
        var categoriesExist = File.Exists(categoriesPath);
        var categoriesText = categoriesExist ? Normalize(File.ReadAllText(categoriesPath)) : RuleTemplates.CategoriesHeader + "\n";
        var sections = RuleTemplates.Categories(categoriesText);
        var categories = loaded.Rules.GroupBy(r => r.Category, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        var added = categories.Where(g => !sections.ContainsKey(g.Key)).ToList();
        var without = categories
            .Where(g => !sections.TryGetValue(g.Key, out var body) || !RuleTemplates.HasInstructions(body))
            .Select(g => g.Key).ToList();
        var categoriesChanged = !categoriesExist || added.Count > 0;

        if (write)
        {
            Directory.CreateDirectory(folder);
            if (backup is not null)
            {
                File.WriteAllText(Path.Join(folder, backup), current!);
            }

            if (ruleChanged)
            {
                File.WriteAllText(rulePath, generated);
            }

            if (categoriesChanged)
            {
                var text = categoriesText.TrimEnd('\n') + "\n";
                foreach (var category in added)
                {
                    text += "\n" + RuleTemplates.Section(category.Key, RuleTemplates.Prefix(category.Select(r => r.Id)));
                }

                File.WriteAllText(categoriesPath, text);
            }
        }

        return new TemplateResult(
            RuleTemplates.Folder + "/" + name, ruleChanged, own is { Length: > 0 }, backup is null ? null : RuleTemplates.Folder + "/" + backup,
            categoriesChanged, [.. added.Select(g => g.Key)], without);
    }

    /// <summary><c>rule.md</c>, or the one other Markdown file in the folder when the owner named the template
    /// differently (the categories file, a README and old copies do not count).</summary>
    private static string TemplateName(string folder)
    {
        if (!Directory.Exists(folder) || File.Exists(Path.Join(folder, RuleTemplates.RuleFile)))
        {
            return RuleTemplates.RuleFile;
        }

        var others = Directory.EnumerateFiles(folder, "*.md")
            .Select(Path.GetFileName).OfType<string>()
            .Where(f => !f.Equals(RuleTemplates.CategoriesFile, StringComparison.OrdinalIgnoreCase)
                && !f.Equals("README.md", StringComparison.OrdinalIgnoreCase)
                && !f.EndsWith(".previous.md", StringComparison.OrdinalIgnoreCase))
            .ToList();
        return others.Count == 1 ? others[0] : RuleTemplates.RuleFile;
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
