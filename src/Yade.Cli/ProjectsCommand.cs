using System.Globalization;
using Yade.Core;
using Yade.Core.Gym;
using Yade.Core.Models;

namespace Yade.Cli;

/// <summary><c>yade projects [add|remove]</c>, <c>yade rules list</c> and the <c>--project</c> shortcut.</summary>
internal static class ProjectsCommand
{
    /// <summary>Runs <c>yade projects …</c>; returns the exit code, or null for an unknown command.</summary>
    public static int? Run(
        string[] args, TextWriter output, Func<string, string?> environment, TextReader? input = null,
        HttpMessageHandler? handler = null, IKeyStore? store = null)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        var positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--projects-file" or "--repo" or "--rules" && i + 1 < args.Length)
            {
                options[args[i]] = args[++i];
            }
            else if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                return null;
            }
            else
            {
                positional.Add(args[i]);
            }
        }

        var file = ProjectSettings.ResolvePath(options.GetValueOrDefault("--projects-file"), environment);
        try
        {
            switch (positional)
            {
                case []:
                    var projects = ProjectSettings.Load(file);
                    if (projects.Count == 0)
                    {
                        output.WriteLine($"No projects yet. Add one: yade projects add <name> --repo <url> --rules <folder>  ({file})");
                    }

                    foreach (var project in projects)
                    {
                        output.WriteLine($"{project.Name}  {project.Rules}  {project.Repository}{(project.Folder is null ? "" : $"  {project.Folder} ({project.Branch})")}");
                    }

                    return 0;
                case ["add", var name] when options.TryGetValue("--repo", out var repo) && options.TryGetValue("--rules", out var folder):
                    _ = Yade.Core.Review.AzureDevOpsRepo.Parse(repo);
                    var rules = Path.GetFullPath(folder);
                    if (!Directory.Exists(rules))
                    {
                        throw new InvalidOperationException($"rule repository folder not found: {rules}");
                    }

                    ProjectSettings.Save(file, new Project(name, repo, rules));
                    output.WriteLine($"Project '{name}' saved in {file}.");
                    return 0;
                case ["add"] or ["add", _]:
                    return AddGuided(file, positional.Count > 1 ? positional[1] : null, options.GetValueOrDefault("--repo"),
                        options.GetValueOrDefault("--rules"), output, input ?? Console.In,
                        () => ModelSelection.LoadCatalog(output, environment, handler, store));
                case ["remove", var name]:
                    output.WriteLine(ProjectSettings.Remove(file, name) ? $"Project '{name}' removed." : $"No project '{name}'.");
                    return 0;
                default:
                    return null;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary>Asks for what is missing of name, repository and rule folder; each answer is checked at once and asked
    /// again when wrong. An empty answer cancels (exit code 1).</summary>
    internal static int AddGuided(
        string file, string? name, string? repo, string? rules, TextWriter output, TextReader input, Func<ModelCatalog?>? catalog = null, string? workingDirectory = null)
    {
        var existing = ProjectSettings.Load(file);
        var guided = repo is null;
        name ??= Ask(output, input, "Project name (e.g. the product or team)", n => n.Contains(' ', StringComparison.Ordinal)
            ? "use no spaces" : null);
        if (name is null)
        {
            return Cancelled(output);
        }

        if (existing.Any(p => p.Name == name))
        {
            output.WriteLine($"  Project '{name}' exists and will be updated.");
        }

        repo ??= Ask(output, input, "Azure DevOps repository URL that is reviewed (https://<server>/<collection>/<project>/_git/<repo>)", r =>
        {
            try
            {
                _ = Yade.Core.Review.AzureDevOpsRepo.Parse(r);
                return null;
            }
            catch (ArgumentException ex)
            {
                return ex.Message;
            }
        });
        if (repo is null)
        {
            return Cancelled(output);
        }

        string? folder = null;
        string? branch = null;
        if (guided)
        {
            (folder, branch, var cancelledCode) = AskCodeCheckout(name, repo, workingDirectory ?? Directory.GetCurrentDirectory(), output, input);
            if (cancelledCode)
            {
                return Cancelled(output);
            }
        }

        rules ??= AskRulesFolder(name, workingDirectory ?? Directory.GetCurrentDirectory(), output, input);
        if (rules is null)
        {
            return Cancelled(output);
        }

        var full = Path.GetFullPath(rules);
        if (!Directory.Exists(full))
        {
            throw new InvalidOperationException($"rule repository folder not found: {full}");
        }

        ProjectSettings.Save(file, new Project(name, repo, full, folder, branch));
        output.WriteLine($"Project '{name}' saved in {file}.");
        if (!Directory.Exists(Path.Join(full, ".git")))
        {
            output.WriteLine($"  Note: {full} is not a git repository yet. Releasing rules commits there: run 'git init' and commit once.");
        }

        if (catalog is not null)
        {
            output.WriteLine();
            output.WriteLine("Models for the gym");
            if (catalog() is { } models)
            {
                ModelSelection.Run(full, models, output, input);
            }
        }

        output.WriteLine();
        output.WriteLine($"Next: yade rules list --project {name}");
        return 0;
    }

    private static bool IsGitUrl(string u) =>
        Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ssh" || u.StartsWith("git@", StringComparison.Ordinal);

    /// <summary>Local clone of the repository to review and the branch to review. A '-' as folder skips the local clone.</summary>
    private static (string? Folder, string? Branch, bool Cancelled) AskCodeCheckout(string name, string url, string baseFolder, TextWriter output, TextReader input)
    {
        var git = new Yade.Core.Cache.GitRunner();
        var suggestion = Path.Join(baseFolder, name);
        output.WriteLine();
        output.WriteLine("Repository to review: local folder");
        while (true)
        {
            output.Write($"  Folder for the clone [{suggestion}], Enter takes it, '-' for none: ");
            var line = input.ReadLine();
            if (line is null)
            {
                output.WriteLine();
                return (null, null, true);
            }

            if (line.Trim() == "-")
            {
                return (null, null, false);
            }

            var folder = Path.GetFullPath(line.Trim().Length == 0 ? suggestion : line.Trim());
            if (Directory.Exists(Path.Join(folder, ".git")))
            {
                output.WriteLine($"  Using the existing clone {folder}");
            }
            else if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
            {
                output.WriteLine("  Not accepted: that folder exists, is not empty and is no git repository.");
                continue;
            }
            else
            {
                output.WriteLine($"  Cloning {url} ...");
                var clone = git.Run(null, "clone", url, folder);
                if (!clone.Succeeded)
                {
                    output.WriteLine($"  Not accepted: clone failed: {clone.Output.ReplaceLineEndings(" ")}");
                    continue;
                }
            }

            var current = git.Run(folder, "rev-parse", "--abbrev-ref", "HEAD") is { Succeeded: true } head ? head.Output.Trim() : "";
            var branch = Ask(output, input, $"Branch to review{(current.Length > 0 ? $" (Enter = {current})" : "")}", _ => null, current);
            if (branch is null)
            {
                return (null, null, true);
            }

            if (branch != current)
            {
                var checkout = git.Run(folder, "checkout", branch);
                if (!checkout.Succeeded)
                {
                    output.WriteLine($"  Note: branch {branch} not checked out here: {checkout.Output.ReplaceLineEndings(" ")}");
                }
            }

            return (folder, branch, false);
        }
    }

    /// <summary>Rule repository: a git URL (cloned) or, without URL, a local folder (created with git init if missing).
    /// The default folder is a sub folder of the current directory. Returns null when cancelled.</summary>
    private static string? AskRulesFolder(string name, string baseFolder, TextWriter output, TextReader input)
    {
        var git = new Yade.Core.Cache.GitRunner();
        var suggestion = Path.Join(baseFolder, name + "-rules");
        output.WriteLine();
        output.WriteLine("Rule repository");
        while (true)
        {
            output.Write("  Git URL of the rule repository, Enter = none (local folder or new): ");
            var url = input.ReadLine();
            if (url is null)
            {
                output.WriteLine();
                return null;
            }

            url = url.Trim();
            if (url.Length > 0 && !IsGitUrl(url))
            {
                output.WriteLine("  Not accepted: expected a git URL (https://..., ssh://... or git@...)");
                continue;
            }

            while (true)
            {
                output.Write($"  Local folder [{suggestion}], Enter takes it: ");
                var line = input.ReadLine();
                if (line is null)
                {
                    output.WriteLine();
                    return null;
                }

                var folder = Path.GetFullPath(line.Trim().Length == 0 ? suggestion : line.Trim());
                var used = Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();
                if (url.Length > 0)
                {
                    if (used)
                    {
                        output.WriteLine("  Not accepted: that folder exists and is not empty.");
                        continue;
                    }

                    output.WriteLine($"  Cloning {url} ...");
                    var clone = git.Run(null, "clone", url, folder);
                    if (clone.Succeeded)
                    {
                        return folder;
                    }

                    output.WriteLine($"  Clone failed: {clone.Output.ReplaceLineEndings(" ")}");
                    break;
                }

                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                    var init = git.Run(folder, "init");
                    output.WriteLine(init.Succeeded ? $"  Created {folder} (git init)" : $"  Created {folder}; git init failed: {init.Output.ReplaceLineEndings(" ")}");
                }

                return folder;
            }
        }
    }

    private static int Cancelled(TextWriter output)
    {
        output.WriteLine("Cancelled, nothing saved.");
        return 1;
    }

    private static string? Ask(TextWriter output, TextReader input, string question, Func<string, string?> check, string? fallback = null)
    {
        while (true)
        {
            output.Write(fallback is null ? $"{question}, empty cancels: " : $"{question}: ");
            var answer = input.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(answer))
            {
                if (!string.IsNullOrEmpty(fallback))
                {
                    return fallback;
                }

                output.WriteLine();
                return null;
            }

            var problem = check(answer);
            if (problem is null)
            {
                return answer;
            }

            output.WriteLine($"  Not accepted: {problem}");
        }
    }

    /// <summary>Replaces <c>--project &lt;name&gt;</c> by the project's rule folder and repository URL.</summary>
    public static string[] Expand(string[] args, Func<string, string?> environment)
    {
        var index = Array.IndexOf(args, "--project");
        if (index < 0 || index + 1 >= args.Length || args.Length < 2)
        {
            return args;
        }

        var fileIndex = Array.IndexOf(args, "--projects-file");
        var file = ProjectSettings.ResolvePath(fileIndex >= 0 && fileIndex + 1 < args.Length ? args[fileIndex + 1] : null, environment);
        var project = ProjectSettings.Find(file, args[index + 1]);
        var rest = args.Where((_, i) => i != index && i != index + 1
            && !(fileIndex >= 0 && (i == fileIndex || i == fileIndex + 1))).ToList();
        if (rest.Count < 2)
        {
            return [.. rest];
        }

        switch (rest[0])
        {
            case "rules" or "gym":
                rest.Insert(2, project.Rules);
                break;
            case "review":
                if (rest[1] is "run" or "false-positive")
                {
                    rest.Insert(2, project.Rules);
                }

                rest.AddRange(["--repo", project.Repository]);
                break;
        }

        return [.. rest];
    }

    /// <summary><c>yade rules list &lt;root&gt;</c>: every rule with status, cases and the last measurement.</summary>
    public static int ListRules(string root, TextWriter output)
    {
        var loaded = RuleLoader.Load(root);
        var expected = ExpectedFindings.Load(root);
        foreach (var rule in loaded.Rules.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            var cases = expected.For(rule.Id);
            var bad = cases.Count(c => c.Expect == Expectation.Finding);
            var good = cases.Count - bad;
            string measured;
            try
            {
                var result = GymResults.Latest(root, rule.Id);
                measured = string.Create(CultureInfo.InvariantCulture, $"measured {result.Started:yyyy-MM-dd}, proposal {result.Proposal ?? "none"}");
            }
            catch (InvalidOperationException)
            {
                measured = "not measured";
            }

            var next = rule.Status switch
            {
                RuleStatus.Draft when !rule.Enabled => "disabled",
                RuleStatus.Draft => bad == 0 || good == 0 ? "next: add cases" : "next: measure",
                RuleStatus.Observe => "next: release when it held up",
                RuleStatus.Released => "active",
                _ => "retired",
            };
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{rule.Id}  {Name(rule.Status)}  {rule.Level}  {GymClassify.Name(rule.Severity)}  cases {bad} bad / {good} good  {measured}  {next}  {rule.Title}"));
        }

        foreach (var error in loaded.Errors.Concat(expected.Errors))
        {
            output.WriteLine(error.ToString());
        }

        return loaded.IsValid && expected.Errors.Count == 0 ? 0 : 1;
    }

    private static string Name(RuleStatus status) => status switch
    {
        RuleStatus.Draft => "draft",
        RuleStatus.Observe => "observe",
        RuleStatus.Released => "released",
        _ => "deprecated",
    };
}
