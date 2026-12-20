using System.Globalization;
using Yade.Application;
using Yade.Core;
using Yade.Core.Docs;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary>Commands of the <c>yade</c> tool.</summary>
internal static class CommandLine
{
    public const string Usage = """
        Usage:  yade setup [--skills-dir <dir>] [--no-path]   (skills for OpenCode / Copilot CLI, settings, first project)
                yade --version
                yade projects [show <name> | sync <name> | remove <name>]
                yade projects add | edit <name>    (guided: code, target branch, rules, rule branch, gym models)
                yade projects add <name> --repo <url> [--branch <b>] (--rules <folder> | --rules-repo <url> [--rules <folder>])
                                 [--rules-branch <b>]
                yade rules validate <root>
                yade rules discover reviewers <root> --repo <url> [--from <date>] [--to <date>]
                yade rules discover collect <root> --repo <url> [--reviewers <id,id>] [--since-last]
                yade rules list <root> [--active] [--plain]
                yade rules examples <root> [<rule-id>]   (## Examples in the rule from its synthetic bad and good case)
                yade rules wiki <root> [--publish [--page-url <url with {id}>]]   (one wiki page per rule into the wiki folder of yade.json;
                                 --publish also writes the examples, sets wiki.pageUrl from the code wiki, commits and pushes)
                yade rules template <root> [--write | --publish]   (templates/rule.md in the current rule format and one section
                                 per category in templates/categories.md; without a flag only shows what would change)
                yade cache checkout <url> <ref> <commit> [--cache <dir>]
                yade cache list [--cache <dir>]
                yade cache prune [--older-than <days>] [--max-size <GB>] [--cache <dir>]
                yade models list [--models <file>]
                yade models select --project <name>   (choose the gym models from the list)
                yade models key set|clear [--models <file>]   (set reads the key from standard input; Windows only)
                yade models copilot on|off [--models <file>]   (also offer the models of your GitHub Copilot license as copilot/<id>)
                yade models copilot login [--models <file>]   (sign in to GitHub Copilot with a code in the browser)
                yade gym measure <root> <rule-id> [--models <id,id>] [--runs <n>] [--parallel <n>] [--max-measurements <n>] [--all] [--no-push]
                yade gym status [<root>]
                yade gym show <root> <rule-id> [--list]
                                 [--models-file <file>] [--cache <dir>]
                yade gym classify <root> <rule-id> [--model <id>] [--models-file <file>]
                yade gym release <root> <rule-id> [--status observe|released] [--model <id>] [--level <id>]
                                 [--severity critical|major|minor] [--no-commit] [--no-push]
                yade gym add-case <root> <rule-id> --name <name> --expect finding|clean --file <path in case>
                                 --from <local file> [--line <n>]
                yade review prs --repo <url> [--target-branch <b>]
                yade review run <root> --repo <url> --pr <id> [--rule <id> | [--category <name>] [--status observe|released]
                                 [--set <name>]] [--models-file <file>]
                yade review pipeline <root> [--repo <url>] [--pr <id>] [--category <name>] [--fail-on major|critical|minor|none] [--no-comments]
                yade review overview <root> --repo <url> --pr <id>[,<id>…] [--all] [--open]   (matrix of the saved reviews per category, no model call; also as HTML page)
                yade review overview <root> --repo <url> --open   (page of the last overview in the browser)
                yade review apply --repo <url> --pr <id> --finding <n>[,<n>]
                yade review false-positive <root> --repo <url> --pr <id> --finding <n> [--reason "<why it is wrong>"]
                yade review show --repo <url> --pr <id> [--finding <n>[,<n>]] [--context <lines>]
                yade review missed <root> --repo <url> --pr <id> --rule <id> --file <path> [--line <n>]
                yade settings export <file> [--include-api-key | --no-expiry]   (encrypted; asks for a password; valid for 24 hours)
                yade settings import <file> [--dry-run] [--overwrite] [--delete-after]   (new entries; --overwrite also changed ones)
                yade stats collect [<root>]   (usage records of reviews into the rule repository's branch yade-stats)
                yade stats show <root> [--since <yyyy-MM-dd>] [--json]   (per rule: applicable, findings, tokens, cost)
                yade report quality|effectiveness|coverage|costs <root> --repo <url> [--from <date>] [--to <date>]
                                 [--format md|json] [--out <file>]   (the reports of the manager; yade report for all options)

        --project <name> replaces <root> and --repo with the project's rule folder and repository
        (yade projects; file projects.json in the local application data folder, or YADE_PROJECTS).
        Azure DevOps sign-in: YADE_AZDO_TOKEN (personal access token), else the Windows sign-in.

        <root> is a rule repository: rules/<category>/<name>.md and an optional yade.json.
        The cache is --cache, else YADE_CACHE, else the local application data folder.
        The model settings are --models, else YADE_MODELS, else models.json in the local application data folder;
        the API key is read from the environment variable named there (default YADE_API_KEY), else from the Windows
        credential store. For gym measure the settings file is --models-file; --models lists model ids to compare,
        else gym.models of yade.json plus the rule's model.
        """;

    /// <summary>Runs the command in <paramref name="args"/>; returns the exit code.</summary>
    public static int Run(string[] args, TextWriter output)
    {
        try
        {
            args = ProjectsCommand.Expand(args, Environment.GetEnvironmentVariable);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }

        return Dispatch(args, output);
    }

    private static int Dispatch(string[] args, TextWriter output) => args switch
    {
        ["--version"] => PrintVersion(output),
        ["setup", .. var setupArgs] => SetupCommand.Run(
            setupArgs, output, Console.In, Environment.GetEnvironmentVariable,
            store: Store) ?? PrintUsage(output),
        ["rules", "validate", var root] => ValidateRules(root, output),
        ["rules", "examples", var examplesRoot] => RulesCommand.Examples(examplesRoot, null, output),
        ["rules", "examples", var examplesRoot, var examplesRule] => RulesCommand.Examples(examplesRoot, examplesRule, output),
        ["rules", "wiki", var wikiRoot, .. var wikiFlags] => RulesCommand.Wiki(wikiRoot, wikiFlags, output, Environment.GetEnvironmentVariable, Store),
        ["rules", "template", var templateRoot, .. var templateFlags] => RulesCommand.Template(templateRoot, templateFlags, output, Environment.GetEnvironmentVariable, Store),
        ["rules", "discover", var discoverAction, var discoverRoot, .. var discoverFlags] => RulesCommand.Discover(
            discoverAction, discoverRoot, discoverFlags, output, Environment.GetEnvironmentVariable, Store),
        ["rules", "list", var listRoot, .. var listFlags] => ProjectsCommand.ListRules(listRoot, output, listFlags, aligned: !Console.IsOutputRedirected),
        ["projects", .. var projectArgs] => ProjectsCommand.Run(projectArgs, output, Environment.GetEnvironmentVariable, Console.In,
            store: Store) ?? PrintUsage(output),
        ["review", .. var reviewArgs] => ReviewCommand.Run(
            reviewArgs, output, Environment.GetEnvironmentVariable,
            store: Store, aligned: !Console.IsOutputRedirected) ?? PrintUsage(output),
        ["cache", .. var rest] => CacheCommand.Run(rest, output, Environment.GetEnvironmentVariable) ?? PrintUsage(output),
        ["settings", .. var rest] => SettingsCommand.Run(rest, output, new SettingsTransferService(YadeEnvironment.ForCurrentUser()), SettingsCommand.ReadPassword,
            confirm: !Console.IsInputRedirected) ?? PrintUsage(output),
        ["stats", .. var rest] => StatsCommand.Run(rest, output, Environment.GetEnvironmentVariable) ?? PrintUsage(output),
        ["report", .. var rest] => ReportCommand.Run(rest, output, Environment.GetEnvironmentVariable, store: Store) ?? PrintUsage(output),
        ["models", .. var rest] => ModelsCommand.Run(
            rest, output, Environment.GetEnvironmentVariable,
            store: Store) ?? PrintUsage(output),
        ["gym", .. var rest] => GymCommand.Run(
            rest, output, Environment.GetEnvironmentVariable,
            store: Store) ?? PrintUsage(output),
        _ => PrintUsage(output),
    };

    /// <summary>The user's credential store (Windows), from the application layer.</summary>
    private static IKeyStore? Store => YadeEnvironment.ForCurrentUser().KeyStore;

    /// <summary>Lists every valid rule (<c>id  status  level  severity  model</c>), then every error.
    /// Exit code 0 without errors, 1 otherwise.</summary>
    internal static int ValidateRules(string root, TextWriter output)
    {
        if (!Directory.Exists(root))
        {
            output.WriteLine($"Folder not found: {root}");
            return 1;
        }

        var result = RuleLoader.Load(root);
        foreach (var rule in result.Rules.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            output.WriteLine(string.Join("  ", rule.Id, Name(rule.Status), rule.Level, Name(rule.Severity), rule.Model));
        }

        foreach (var error in result.Errors)
        {
            output.WriteLine(error.ToString());
        }

        // add-rule-templates 1.7: a warning only, the exit code stays.
        var template = Directory.Exists(Path.Join(root, RuleTemplates.Folder)) ? RuleTemplateService.Plan(root) : null;
        if (template is { RuleChanged: true } && File.Exists(Path.Join(root, template.RuleFile)))
        {
            output.WriteLine($"warning: {template.RuleFile} is older than the rule format; update it with yade rules template {root} --publish");
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{result.Rules.Count} valid rules, {result.Errors.Count} errors"));
        return result.IsValid ? 0 : 1;
    }

    private static int PrintVersion(TextWriter output)
    {
        output.WriteLine(SetupCommand.Describe());
        return 0;
    }

    private static int PrintUsage(TextWriter output)
    {
        output.WriteLine(Usage);
        return 2;
    }

    private static string Name(RuleStatus status) => status switch
    {
        RuleStatus.Draft => "draft",
        RuleStatus.Observe => "observe",
        RuleStatus.Released => "released",
        _ => "deprecated",
    };

    private static string Name(Severity severity) => severity switch
    {
        Severity.Critical => "critical",
        Severity.Major => "major",
        _ => "minor",
    };
}
