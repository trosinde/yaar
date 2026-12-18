using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Yade.Core;
using Yade.Core.Gym;
using Yade.Core.Models;
using Yade.Core.Review;

namespace Yade.Cli;

/// <summary>Guided <c>yade projects add|edit</c> (change add-guided-project-setup, design D1 and D2). Every answer is
/// checked before the next question; nothing is saved before the summary. Cancelling throws
/// <see cref="OperationCanceledException"/>.</summary>
internal sealed class ProjectDialog(
    TextWriter output,
    TextReader input,
    Func<string, AzureDevOpsHost> host,
    string signIn,
    RuleRepository rules,
    string rulesRoot,
    string workingDirectory,
    Func<ModelCatalog?>? catalog)
{
    private const int MaxListed = 15;

    /// <summary>Runs the dialogue; returns the project to save and the gym models to write (null: unchanged).</summary>
    public (Project Project, IReadOnlyList<string>? GymModels) Run(IReadOnlyList<Project> existing, Project? current, string? name)
    {
        output.WriteLine(current is null
            ? "New YADE project. Empty answer or Ctrl+C cancels; nothing is saved before the summary."
            : $"Edit project '{current.Name}'. Enter keeps the value in brackets; nothing is saved before the summary.");
        output.WriteLine();

        name = current?.Name ?? name ?? Ask("Project name", null, NameProblem);
        if (current is null && existing.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            output.WriteLine($"  Project '{name}' exists; saving will replace it.");
        }

        output.WriteLine("1/4 Source code");
        IReadOnlyList<string> branches = [];
        string? defaultBranch = null;
        var repo = Ask("Azure DevOps repository URL", current?.Repository, url =>
        {
            try
            {
                var azure = host(url);
                output.Write("  Checking access ... ");
                (defaultBranch, branches) = azure.BranchesAsync().GetAwaiter().GetResult();
                var open = azure.ListActiveAsync().GetAwaiter().GetResult().Count;
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"ok ({signIn}), default branch {defaultBranch ?? "none"}, {open} open pull requests"));
                return null;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or HttpRequestException or TaskCanceledException)
            {
                output.WriteLine();
                return ex.Message;
            }
        });
        var branch = Ask("Target branch – only pull requests into this branch are reviewed",
            current?.Branch ?? defaultBranch, b => branches.Contains(b, StringComparer.Ordinal) ? null : NotFound(b, branches));

        output.WriteLine("2/4 Rule repository");
        var hint = current?.RulesRepository is null ? "" : " ('-' for a local folder)";
        var rulesRepository = AskOptional($"Git URL of the rule repository, or Enter for a local folder{hint}", current?.RulesRepository);
        string folder;
        string? rulesBranch;
        if (rulesRepository is not null)
        {
            IReadOnlyList<string> remote = [];
            string? remoteDefault = null;
            var rulesUrl = Ask("Git URL of the rule repository", rulesRepository, url =>
            {
                try
                {
                    output.Write("  Checking access ... ");
                    (remoteDefault, remote) = rules.RemoteBranches(url);
                    output.WriteLine("ok, branches: " + List(remote));
                    return null;
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
                {
                    output.WriteLine();
                    return ex.Message;
                }
            }, askFirst: false);
            var cloneBranch = Ask("Rule branch", current?.RulesBranch ?? remoteDefault ?? "main",
                b => remote.Contains(b, StringComparer.Ordinal) ? null : NotFound(b, remote));
            rulesRepository = rulesUrl;
            rulesBranch = cloneBranch;
            folder = Ask("Working folder for the rules", current?.Rules ?? Path.Join(rulesRoot, name), f =>
            {
                try
                {
                    var full = Path.GetFullPath(f);
                    output.Write("  Cloning ... ");
                    var done = rules.CloneOrReuse(rulesUrl, cloneBranch, full);
                    output.WriteLine($"{done}, on {cloneBranch} ({rules.Head(full)})");
                    return null;
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException)
                {
                    output.WriteLine();
                    return ex.Message;
                }
            });
            folder = Path.GetFullPath(folder);
        }
        else
        {
            folder = Path.GetFullPath(Ask("Local folder of the rule repository", current?.Rules ?? workingDirectory,
                f => Directory.Exists(Path.GetFullPath(f)) ? null : "folder not found"));
            if (rules.IsWorkTree(folder))
            {
                var local = rules.LocalBranches(folder);
                var checkedOut = rules.CurrentBranch(folder);
                rulesBranch = Ask("Rule branch", current?.RulesBranch ?? checkedOut,
                    b => local.Contains(b, StringComparer.Ordinal) ? null : NotFound(b, local));
                if (rulesBranch != checkedOut)
                {
                    output.WriteLine($"  Note: the folder is on '{checkedOut}'; commands with this project stop until you run git checkout {rulesBranch}.");
                }
            }
            else
            {
                rulesBranch = null;
                output.WriteLine("  Note: not a git repository; releasing rules commits there, so run git init and commit once.");
            }
        }

        CheckRules(folder);

        output.WriteLine("3/4 Models for the gym");
        var gymModels = ChooseModels(folder);

        output.WriteLine("4/4 Summary");
        var project = new Project(name, repo, folder, branch, rulesRepository, rulesBranch);
        foreach (var line in Summary(project, gymModels ?? YadeConfig.Load(folder, new List<RuleError>()).Gym.Models))
        {
            output.WriteLine("  " + line);
        }

        if (!Confirm("Save?", true))
        {
            throw new OperationCanceledException();
        }

        return (project, gymModels);
    }

    /// <summary>The summary lines, also used by <c>yade projects show</c>.</summary>
    public static IEnumerable<string> Summary(Project project, IReadOnlyList<string> gymModels)
    {
        ArgumentNullException.ThrowIfNull(project);
        yield return "Name           " + project.Name;
        yield return "Code           " + project.Repository;
        yield return "Target branch  " + (project.Branch ?? "(default branch)");
        yield return "Rules          " + (project.RulesRepository ?? "(local folder)");
        yield return "Rule branch    " + (project.RulesBranch ?? "(current branch)");
        yield return "Rule folder    " + project.Rules;
        yield return "Gym models     " + (gymModels.Count == 0 ? "(none; the rule's own model)" : string.Join(", ", gymModels));
    }

    /// <summary>Writes <c>gym.models</c> into <c>yade.json</c> of the rule folder and keeps everything else.</summary>
    public static void WriteGymModels(string folder, IReadOnlyList<string> models)
    {
        ArgumentNullException.ThrowIfNull(models);
        var file = Path.Join(folder, YadeConfig.FileName);
        var json = File.Exists(file)
            ? JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
                ?? throw new InvalidOperationException($"{file}: expected an object")
            : new JsonObject();
        if (json["gym"] is not JsonObject gym)
        {
            gym = new JsonObject();
            json["gym"] = gym;
        }

        var array = new JsonArray();
        foreach (var model in models)
        {
            array.Add(model);
        }

        gym["models"] = array;
        File.WriteAllText(file, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

    private void CheckRules(string folder)
    {
        output.Write("  Checking rules ... ");
        var loaded = RuleLoader.Load(folder);
        var cases = ExpectedFindings.Load(folder);
        var withCases = loaded.Rules.Count(r => cases.For(r.Id).Count > 0);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{loaded.Rules.Count} rules: {Count(loaded, RuleStatus.Released)} released, {Count(loaded, RuleStatus.Observe)} observe, " +
            $"{Count(loaded, RuleStatus.Draft)} draft; {loaded.Errors.Count + cases.Errors.Count} errors; {withCases} with test cases"));
        foreach (var error in loaded.Errors.Concat(cases.Errors).Take(5))
        {
            output.WriteLine("    " + error);
        }
    }

    private static int Count(RuleSet rules, RuleStatus status) => rules.Rules.Count(r => r.Status == status);

    private IReadOnlyList<string>? ChooseModels(string folder)
    {
        var configured = YadeConfig.Load(folder, new List<RuleError>()).Gym.Models;
        output.WriteLine("  Models of yade.json in the rule repository: " + (configured.Count == 0 ? "none" : string.Join(", ", configured)));
        ModelCatalog? models;
        try
        {
            models = catalog?.Invoke();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or HttpRequestException
            or TaskCanceledException or PlatformNotSupportedException)
        {
            output.WriteLine("  Model list not available (" + ex.Message + "); choose later with yade projects edit.");
            return null;
        }

        if (models is null)
        {
            output.WriteLine("  No model endpoint set up (yade setup); choose later with yade projects edit.");
            return null;
        }

        if (configured.Count > 0 && Confirm("Keep them?", true))
        {
            return null;
        }

        var list = models.Models;
        for (var i = 0; i < list.Count; i++)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"    {i + 1,2}  {list[i].Id}  {(list[i].Price is { } price ? price.ToString() : "no price")}"));
        }

        List<string> chosen = [];
        Ask("Numbers of the models to compare, e.g. 1,3", null, text =>
        {
            chosen = [];
            foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1 || n > list.Count)
                {
                    return $"'{part}' is not a number from the list";
                }

                chosen.Add(list[n - 1].Id);
            }

            return chosen.Count == 0 ? "choose at least one model" : null;
        });
        return chosen.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Asks until the check passes. Enter takes the default; without default an empty answer cancels.</summary>
    private string Ask(string question, string? fallback, Func<string, string?> check, bool askFirst = true)
    {
        if (!askFirst && fallback is not null && check(fallback) is null)
        {
            return fallback;
        }

        while (true)
        {
            output.Write(fallback is null ? $"  {question}: " : $"  {question} [{fallback}]: ");
            var line = input.ReadLine() ?? throw new OperationCanceledException();
            var answer = line.Trim();
            if (answer.Length == 0)
            {
                answer = fallback ?? throw new OperationCanceledException();
            }

            if (check(answer) is { } problem)
            {
                output.WriteLine("  Not accepted: " + problem);
                continue;
            }

            return answer;
        }
    }

    /// <summary>Asks once; Enter takes the default (may be none), '-' gives none.</summary>
    private string? AskOptional(string question, string? fallback)
    {
        output.Write(fallback is null ? $"  {question}: " : $"  {question} [{fallback}]: ");
        var line = (input.ReadLine() ?? throw new OperationCanceledException()).Trim();
        return line == "-" ? null : line.Length == 0 ? fallback : line;
    }

    private bool Confirm(string question, bool fallback)
    {
        while (true)
        {
            output.Write($"  {question} [{(fallback ? "Y/n" : "y/N")}]: ");
            var answer = (input.ReadLine() ?? throw new OperationCanceledException()).Trim().ToUpperInvariant();
            switch (answer)
            {
                case "":
                    return fallback;
                case "Y" or "YES" or "J" or "JA":
                    return true;
                case "N" or "NO" or "NEIN":
                    return false;
            }
        }
    }

    private static string? NameProblem(string name) =>
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? null : "use letters, digits, '-' or '_'";

    private static string NotFound(string branch, IReadOnlyList<string> branches) =>
        $"branch '{branch}' not found; branches: {List(branches)}";

    private static string List(IReadOnlyList<string> items) =>
        items.Count == 0 ? "(none)" : string.Join(", ", items.Take(MaxListed)) + (items.Count > MaxListed ? ", …" : "");
}
