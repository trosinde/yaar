using System.Globalization;
using Yade.Core;
using Yade.Core.Gym;

namespace Yade.Cli;

/// <summary><c>yade projects [add|remove]</c>, <c>yade rules list</c> and the <c>--project</c> shortcut.</summary>
internal static class ProjectsCommand
{
    /// <summary>Runs <c>yade projects …</c>; returns the exit code, or null for an unknown command.</summary>
    public static int? Run(string[] args, TextWriter output, Func<string, string?> environment)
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
                        output.WriteLine($"{project.Name}  {project.Rules}  {project.Repository}");
                    }

                    return 0;
                case ["add", var name] when options.ContainsKey("--repo") && options.ContainsKey("--rules"):
                    _ = Yade.Core.Review.AzureDevOpsRepo.Parse(options["--repo"]);
                    var rules = Path.GetFullPath(options["--rules"]);
                    if (!Directory.Exists(rules))
                    {
                        throw new InvalidOperationException($"rule repository folder not found: {rules}");
                    }

                    ProjectSettings.Save(file, new Project(name, options["--repo"], rules));
                    output.WriteLine($"Project '{name}' saved in {file}.");
                    return 0;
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
