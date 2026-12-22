using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Docs;
using Yaar.Core.Models;

namespace Yaar.Cli;

/// <summary>Commands of the <c>yaar</c> tool.</summary>
internal static class CommandLine
{
    public const string Usage = """
        Usage:  yaar setup [--skills-dir <dir>] [--no-path]   (skills for OpenCode / Copilot CLI, settings, first project)
                yaar --version
                yaar projects [show <name> | sync <name> | remove <name>]
                yaar projects add | edit <name>    (guided: code, target branch, rules, rule branch, gym models)
                yaar projects add <name> --repo <url> [--branch <b>] (--rules <folder> | --rules-repo <url> [--rules <folder>])
                                 [--rules-branch <b>]
                yaar rules validate <root>
                yaar rules discover reviewers <root> --repo <url> [--from <date>] [--to <date>]
                yaar rules discover collect <root> --repo <url> [--reviewers <id,id>] [--since-last]
                yaar rules discover analyze <root> --repo <url> [--yes]   (rule candidates from the collected comments, without OpenCode)
                yaar rules discover candidates <root> --repo <url>
                yaar rules discover create|cases|skip <root> --repo <url> --candidates <c1,c2>
                yaar rules improve <root> <rule-id> [--case-only] [--yes] | --show | --accept | --reject
                                 (proposal for a rule that fails the gym, without OpenCode; at most three rounds)
                yaar rules list <root> [--active] [--plain]
                yaar rules examples <root> [<rule-id>]   (## Examples in the rule from its synthetic bad and good case)
                yaar rules wiki <root> [--publish [--page-url <url with {id}>]]   (one wiki page per rule into the wiki folder of yaar.json;
                                 --publish also writes the examples, sets wiki.pageUrl from the code wiki, commits and pushes)
                yaar rules template <root> [--write | --publish]   (templates/rule.md in the current rule format and one section
                                 per category in templates/categories.md; without a flag only shows what would change)
                yaar cache checkout <url> <ref> <commit> [--cache <dir>]
                yaar cache list [--cache <dir>]
                yaar cache prune [--older-than <days>] [--max-size <GB>] [--cache <dir>]
                yaar models list [--models <file>]
                yaar models select --project <name>   (choose the gym models from the list)
                yaar models key set|clear [--models <file>]   (set reads the key from standard input; Windows only)
                yaar models copilot on|off [--models <file>]   (also offer the models of your GitHub Copilot license as copilot/<id>)
                yaar models copilot login [--models <file>]   (sign in to GitHub Copilot with a code in the browser)
                yaar gym measure <root> <rule-id> [--models <id,id>] [--runs <n>] [--parallel <n>] [--max-measurements <n>] [--all] [--no-push]
                yaar gym status [<root>]
                yaar gym show <root> <rule-id> [--list]
                                 [--models-file <file>] [--cache <dir>]
                yaar gym classify <root> <rule-id> [--model <id>] [--models-file <file>]
                yaar gym release <root> <rule-id> [--status draft|observe|released] [--model <id>] [--level <id>]
                                 [--severity critical|major|minor] [--reason <text>] [--no-commit] [--no-push]
                yaar gym add-case <root> <rule-id> --name <name> --expect finding|clean --file <path in case>
                                 --from <local file> [--line <n>]
                yaar review prs --repo <url> [--target-branch <b>]
                yaar review run <root> --repo <url> --pr <id> [--rule <id> | [--category <name>] [--status observe|released]
                                 [--set <name>] [--all]] [--models-file <file>]   (at the same commit only new, changed and failed rules; --all: every rule)
                yaar review pipeline <root> [--repo <url>] [--pr <id>] [--category <name>] [--fail-on major|critical|minor|none] [--no-comments]
                yaar review overview <root> --repo <url> --pr <id>[,<id>…] [--all] [--open]   (matrix of the saved reviews per category, no model call; also as HTML page)
                yaar review overview <root> --repo <url> --open   (page of the last overview in the browser)
                yaar review apply --repo <url> --pr <id> --finding <n>[,<n>]
                yaar review false-positive <root> --repo <url> --pr <id> --finding <n> [--reason "<why it is wrong>"]
                yaar review show --repo <url> --pr <id> [--finding <n>[,<n>]] [--context <lines>]
                yaar review missed <root> --repo <url> --pr <id> --rule <id> --file <path> [--line <n>] [--comment <text>]
                yaar review group <root> --repo <url> [--pr <id>] [--yes]   (findings with one cause of saved reviews as one; no rule runs; --yes after the estimate)
                yaar review export <file> --project <name> [--since <yyyy-MM-dd>]   (saved reviews with code quotes, for another computer or YAAR Web)
                yaar review import <file> [--dry-run]   (new and newer reviews of pull requests of your projects; cost nothing here)
                yaar review sync --project <name>   (with the project's YAAR server: send waiting reviews, fetch new ones of others)
                yaar settings export <file> [--include-keys]   (with the API key and the results keys: asks for a password, valid for 24 hours; without: neither)
                yaar settings import <file> [--dry-run] [--overwrite] [--delete-after]   (new entries; --overwrite also changed ones)
                yaar stats collect [<root>]   (usage records of reviews into the rule repository's branch yaar-stats)
                yaar stats show <root> [--since <yyyy-MM-dd>] [--json]   (per rule: applicable, findings, tokens, cost)
                yaar report quality|effectiveness|coverage|costs|performance <root> --repo <url> [--from <date>] [--to <date>]
                                 [--format md|json] [--out <file>]   (the reports of the manager; yaar report for all options)

        --project <name> replaces <root> and --repo with the project's rule folder and repository
        (yaar projects; file projects.json in the local application data folder, or YAAR_PROJECTS).
        Azure DevOps sign-in: YAAR_AZDO_TOKEN (personal access token), else the Windows sign-in.

        <root> is a rule repository: rules/<category>/<name>.md and an optional yaar.json.
        The cache is --cache, else YAAR_CACHE, else the local application data folder.
        The model settings are --models, else YAAR_MODELS, else models.json in the local application data folder;
        the API key is read from the environment variable named there (default YAAR_API_KEY), else from the Windows
        credential store. For gym measure the settings file is --models-file; --models lists model ids to compare,
        else gym.models of yaar.json plus the rule's model.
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
        ["rules", "improve", var improveRoot, var improveRule, .. var improveFlags] => RulesCommand.Improve(
            improveRoot, improveRule, improveFlags, output, Environment.GetEnvironmentVariable, Store),
        ["rules", "discover", var discoverAction, var discoverRoot, .. var discoverFlags] => RulesCommand.Discover(
            discoverAction, discoverRoot, discoverFlags, output, Environment.GetEnvironmentVariable, Store),
        ["rules", "list", var listRoot, .. var listFlags] => ProjectsCommand.ListRules(listRoot, output, listFlags, aligned: !Console.IsOutputRedirected),
        ["projects", .. var projectArgs] => ProjectsCommand.Run(projectArgs, output, Environment.GetEnvironmentVariable, Console.In,
            store: Store) ?? PrintUsage(output),
        ["review", "export" or "import" or "sync", ..] => ReviewTransferCommand.Run(args[1..], output, Environment.GetEnvironmentVariable, store: Store) ?? PrintUsage(output),
        ["review", .. var reviewArgs] => ReviewCommand.Run(
            reviewArgs, output, Environment.GetEnvironmentVariable,
            store: Store, aligned: !Console.IsOutputRedirected) ?? PrintUsage(output),
        ["cache", .. var rest] => CacheCommand.Run(rest, output, Environment.GetEnvironmentVariable) ?? PrintUsage(output),
        ["settings", .. var rest] => SettingsCommand.Run(rest, output, new SettingsTransferService(YaarEnvironment.ForCurrentUser()), SettingsCommand.ReadPassword,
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
    private static IKeyStore? Store => YaarEnvironment.ForCurrentUser().KeyStore;

    /// <summary>Lists every valid rule (<c>id  status  level  severity  model</c>), then every error.
    /// Exit code 0 without errors, 1 otherwise.</summary>
    internal static int ValidateRules(string root, TextWriter output)
    {
        if (!Directory.Exists(root))
        {
            output.WriteLine($"Folder not found: {root}");
            return 1;
        }

        var result = ProjectService.Validate(root);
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
            output.WriteLine($"warning: {template.RuleFile} is older than the rule format; update it with yaar rules template {root} --publish");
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
