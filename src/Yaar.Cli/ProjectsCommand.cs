using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Models;

namespace Yaar.Cli;

/// <summary><c>yaar projects [add|remove]</c>, <c>yaar rules list</c> and the <c>--project</c> shortcut.</summary>
internal static class ProjectsCommand
{
    private static readonly string[] Options =
        ["--projects-file", "--repo", "--branch", "--rules", "--rules-repo", "--rules-branch", "--models-file", "--api-version"];

    /// <summary>Runs <c>yaar projects [add|edit|show|sync|remove]</c>; returns the exit code, or null for an unknown command.</summary>
    public static int? Run(
        string[] args,
        TextWriter output,
        Func<string, string?> environment,
        TextReader? input = null,
        HttpMessageHandler? handler = null,
        IKeyStore? store = null,
        string? rulesRoot = null)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        var positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            if (Array.IndexOf(Options, args[i]) >= 0 && i + 1 < args.Length)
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

        var yaar = new YaarEnvironment(environment, store, handler);
        var projects = new ProjectService(yaar);
        var file = projects.ProjectsFile(options.GetValueOrDefault("--projects-file"));
        try
        {
            switch (positional)
            {
                case []:
                    var all = ProjectService.List(file);
                    if (all.Count == 0)
                    {
                        output.WriteLine($"No projects yet. Add one: yaar projects add  ({file})");
                    }

                    foreach (var project in all)
                    {
                        output.WriteLine($"{project.Name}  {project.Repository} ({project.Branch ?? "default branch"})  rules {project.Rules}"
                            + (project.RulesBranch is null ? "" : $" ({project.RulesBranch})"));
                    }

                    return 0;
                case ["show", var showName]:
                    var shown = ProjectService.Details(file, showName);
                    foreach (var line in ProjectDialog.Summary(shown.Project, shown.GymModels, shown.DefaultModel))
                    {
                        output.WriteLine(line);
                    }

                    return 0;
                case ["add", var name] when options.TryGetValue("--repo", out var repo):
                    var added = projects.Add(file, new ProjectRequest(name, repo, options.GetValueOrDefault("--branch"), options.GetValueOrDefault("--rules"),
                        options.GetValueOrDefault("--rules-repo"), options.GetValueOrDefault("--rules-branch"), rulesRoot ?? DefaultRulesRoot,
                        options.GetValueOrDefault("--api-version")));
                    output.WriteLine($"Project '{added.Name}' saved in {file}.");
                    return 0;
                case ["add"] or ["add", _] or ["edit", _]:
                    return Dialog(yaar, projects, file, positional, options, output, input ?? Console.In, rulesRoot ?? DefaultRulesRoot);
                case ["sync", var syncName]:
                    var synced = projects.Sync(file, syncName);
                    output.WriteLine($"Rules of '{synced.Project.Name}' ({synced.Branch}): {synced.Result}");
                    return 0;
                case ["remove", var removeName]:
                    output.WriteLine(ProjectService.Remove(file, removeName) ? $"Project '{removeName}' removed." : $"No project '{removeName}'.");
                    return 0;
                default:
                    return null;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException
            or HttpRequestException or TaskCanceledException)
        {
            output.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    /// <summary>Default folder for rule repositories cloned by YAAR.</summary>
    public static string DefaultRulesRoot => ProjectService.DefaultRulesRoot;

    private static int Dialog(
        YaarEnvironment yaar, ProjectService projects, string file, List<string> positional, Dictionary<string, string> options,
        TextWriter output, TextReader input, string rulesRoot)
    {
        var existing = ProjectService.List(file);
        var current = positional[0] == "edit" ? ProjectService.Find(file, positional[1]) : null;
        using var azure = yaar.ConnectAzure(options.GetValueOrDefault("--api-version"));
        var models = new ModelService(yaar);
        var dialog = new ProjectDialog(output, input, azure.Host, azure.SignIn, projects.Rules, rulesRoot, Directory.GetCurrentDirectory(),
            () => models.CatalogIfSetUp(options.GetValueOrDefault("--models-file")));
        try
        {
            var (project, gymModels, defaultModel) = dialog.Run(existing, current, positional.Count > 1 && current is null ? positional[1] : null);
            if (ProjectService.Save(file, project, current, gymModels, defaultModel))
            {
                output.WriteLine($"  {YaarConfig.FileName} in the rule folder updated (not committed).");
            }

            output.WriteLine($"Saved in {file}.");
            output.WriteLine();
            output.WriteLine($"Next: yaar rules list --project {project.Name}     (which rules need cases, measuring or release)");
            output.WriteLine($"      yaar review prs --project {project.Name}     (open pull requests into {project.Branch ?? "the default branch"})");
            return 0;
        }
        catch (OperationCanceledException)
        {
            output.WriteLine();
            output.WriteLine("Cancelled, nothing saved.");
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
        var projects = new ProjectService(new YaarEnvironment(environment));
        var file = projects.ProjectsFile(fileIndex >= 0 && fileIndex + 1 < args.Length ? args[fileIndex + 1] : null);
        var project = ProjectService.Find(file, args[index + 1]);
        var rest = args.Where((_, i) => i != index && i != index + 1
            && !(fileIndex >= 0 && (i == fileIndex || i == fileIndex + 1))).ToList();
        if (rest.Count < 2)
        {
            return [.. rest];
        }

        var usesRules = rest[0] is "rules" or "gym" or "stats" or "report" || (rest[0] == "review" && rest[1] is "run" or "overview" or "false-positive" or "missed");
        if (usesRules)
        {
            projects.EnsureRulesBranch(project);
        }

        switch (rest[0])
        {
            case "rules" when rest[1] == "discover" && rest.Count >= 3:
                rest.Insert(3, project.Rules);
                rest.AddRange(["--repo", project.Repository, "--name", project.Name]);
                if (project.Branch is not null)
                {
                    rest.AddRange(["--target-branch", project.Branch]);
                }

                break;
            case "report" when rest.Count >= 2:
                rest.Insert(2, project.Rules);
                rest.AddRange(["--repo", project.Repository, "--name", project.Name]);
                if (project.Branch is not null)
                {
                    rest.AddRange(["--target-branch", project.Branch]);
                }

                break;
            case "rules" or "gym" or "stats":
                rest.Insert(2, project.Rules);
                break;
            case "review":
                if (rest[1] is "run" or "overview" or "false-positive" or "missed")
                {
                    rest.Insert(2, project.Rules);
                }

                rest.AddRange(["--repo", project.Repository]);
                if (rest[1] == "prs" && project.Branch is not null)
                {
                    rest.AddRange(["--target-branch", project.Branch]);
                }

                break;
        }

        return [.. rest];
    }

    /// <summary><c>yaar rules list &lt;root&gt; [--active] [--plain]</c>: every rule with category, status, level, severity, cases, the last
    /// measurement and the next step as one Markdown table; <c>--active</c> only observe and released,
    /// <c>--plain</c> one line per rule. <c>--table</c> is still accepted and changes nothing. <paramref name="aligned"/>
    /// prints padded columns instead of Markdown, for a person at a console (Markdown is for agents, which render it).</summary>
    public static int ListRules(string root, TextWriter output, IReadOnlyList<string>? flags = null, bool aligned = false)
    {
        flags ??= [];
        if (flags.FirstOrDefault(f => f is not ("--active" or "--table" or "--plain")) is { } unknown)
        {
            output.WriteLine($"error: unknown option {unknown}; expected --active or --plain");
            return 2;
        }

        var activeOnly = flags.Contains("--active");
        var table = !flags.Contains("--plain");
        var overview = ProjectService.Overview(root, activeOnly);
        var rows = overview.Rows;

        if (table)
        {
            // One table with the category as a column, and a short "Measured" (change change-rules-table-category).
            string[] header = ["#", "Rule", "Category", "Title", "Status", "In review", "Level", "Severity", "Cases bad / good", "Measured", "Next"];
            var cells = rows.Select((row, i) => new[]
            {
                (i + 1).ToString(CultureInfo.InvariantCulture), row.Id, row.Category, row.Title, row.Status, row.InReview ? "yes" : "no",
                row.Level, row.Severity, string.Create(CultureInfo.InvariantCulture, $"{row.Bad} / {row.Good}"), Measured(row), row.Next,
            }).ToList();
            if (cells.Count == 0)
            {
                // "No rules." follows below.
            }
            else if (aligned)
            {
                var widths = header.Select((h, c) => cells.Select(r => Clip(r[c], c).Length).Prepend(h.Length).Max()).ToArray();
                var border = "+" + string.Concat(widths.Select(w => new string('-', w + 2) + "+"));
                output.WriteLine(border);
                output.WriteLine("| " + string.Join(" | ", header.Select((h, c) => h.PadRight(widths[c]))) + " |");
                output.WriteLine(border);
                foreach (var row in cells)
                {
                    output.WriteLine("| " + string.Join(" | ", row.Select((cell, c) => Clip(cell, c).PadRight(widths[c]))) + " |");
                }

                output.WriteLine(border);
            }
            else
            {
                output.WriteLine("| " + string.Join(" | ", header) + " |");
                output.WriteLine("|" + string.Concat(header.Select(_ => "---|")));
                foreach (var row in cells)
                {
                    output.WriteLine("| " + string.Join(" | ", row.Select(Cell)) + " |");
                }
            }

            output.WriteLine();
        }
        else
        {
            foreach (var row in rows)
            {
                var measured = row.Measured is null ? "not measured" : $"measured {row.Measured}, proposal {row.Model ?? "none"}";
                var next = row.Next is "active" or "disabled" or "retired" ? row.Next : "next: " + row.Next;
                output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{row.Id}  {row.Category}  {row.Status}  {row.Level}  {row.Severity}  cases {row.Bad} bad / {row.Good} good  {measured}  {next}  {row.Title}"));
            }
        }

        if (rows.Count == 0)
        {
            output.WriteLine(activeOnly ? "No active rules (observe or released)." : "No rules.");
        }

        foreach (var error in overview.Errors)
        {
            output.WriteLine(error);
        }

        return overview.IsValid ? 0 : 1;
    }

    /// <summary>Long titles are shortened in the console table only.</summary>
    private static string Clip(string text, int column) => column == 3 && text.Length > 48 ? text[..47] + "…" : text;

    /// <summary><c>2026-12-18 ✓ model-a</c> when a model passed, <c>2026-12-18 ✗ bad 0/1, good 2/2</c> when none did,
    /// <c>-</c> when the rule was never measured.</summary>
    private static string Measured(RuleRow row) => row.Measured is null ? "-"
        : row.Model is not null ? $"{row.Measured} ✓ {row.Model}"
        : $"{row.Measured} ✗ {row.Quality ?? "no model"}";

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");
}
