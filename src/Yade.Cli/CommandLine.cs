using System.Globalization;
using Yade.Core;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary>Commands of the <c>yade</c> tool.</summary>
internal static class CommandLine
{
    public const string Usage = """
        Usage:  yade rules validate <root>
                yade cache checkout <url> <ref> <commit> [--cache <dir>]
                yade cache list [--cache <dir>]
                yade cache prune [--older-than <days>] [--max-size <GB>] [--cache <dir>]
                yade models list [--models <file>]
                yade models key set|clear [--models <file>]   (set reads the key from standard input; Windows only)
                yade gym measure <root> <rule-id> [--models <id,id>] [--runs <n>] [--parallel <n>]
                                 [--models-file <file>] [--cache <dir>]
                yade gym classify <root> <rule-id> [--model <id>] [--models-file <file>]
                yade gym release <root> <rule-id> [--status observe|released] [--model <id>] [--level <id>]
                                 [--severity critical|major|minor] [--no-commit]
                yade gym add-case <root> <rule-id> --name <name> --expect finding|clean --file <path in case>
                                 --from <local file> [--line <n>]

        <root> is a rule repository: rules/<category>/<name>.md and an optional yade.json.
        The cache is --cache, else YADE_CACHE, else the local application data folder.
        The model settings are --models, else YADE_MODELS, else models.json in the local application data folder;
        the API key is read from the environment variable named there (default YADE_API_KEY), else from the Windows
        credential store. For gym measure the settings file is --models-file; --models lists model ids to compare,
        else gym.models of yade.json plus the rule's model.
        """;

    /// <summary>Runs the command in <paramref name="args"/>; returns the exit code.</summary>
    public static int Run(string[] args, TextWriter output) => args switch
    {
        ["rules", "validate", var root] => ValidateRules(root, output),
        ["cache", .. var rest] => CacheCommand.Run(rest, output, Environment.GetEnvironmentVariable) ?? PrintUsage(output),
        ["models", .. var rest] => ModelsCommand.Run(
            rest, output, Environment.GetEnvironmentVariable,
            store: ProtectedKeyStore.IsSupported ? new ProtectedKeyStore() : null) ?? PrintUsage(output),
        ["gym", .. var rest] => GymCommand.Run(
            rest, output, Environment.GetEnvironmentVariable,
            store: ProtectedKeyStore.IsSupported ? new ProtectedKeyStore() : null) ?? PrintUsage(output),
        _ => PrintUsage(output),
    };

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

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{result.Rules.Count} valid rules, {result.Errors.Count} errors"));
        return result.IsValid ? 0 : 1;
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
