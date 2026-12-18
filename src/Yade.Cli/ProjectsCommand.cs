using System.Globalization;
using Yade.Core;
using Yade.Core.Cache;
using Yade.Core.Gym;
using Yade.Core.Models;
using Yade.Core.Review;

namespace Yade.Cli;

/// <summary><c>yade projects [add|remove]</c>, <c>yade rules list</c> and the <c>--project</c> shortcut.</summary>
internal static class ProjectsCommand
{
    private static readonly string[] Options =
        ["--projects-file", "--repo", "--branch", "--rules", "--rules-repo", "--rules-branch", "--models-file", "--api-version"];

    /// <summary>Runs <c>yade projects [add|edit|show|sync|remove]</c>; returns the exit code, or null for an unknown command.</summary>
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

        var file = ProjectSettings.ResolvePath(options.GetValueOrDefault("--projects-file"), environment);
        var rules = new RuleRepository(new GitRunner());
        try
        {
            switch (positional)
            {
                case []:
                    var projects = ProjectSettings.Load(file);
                    if (projects.Count == 0)
                    {
                        output.WriteLine($"No projects yet. Add one: yade projects add  ({file})");
                    }

                    foreach (var project in projects)
                    {
                        output.WriteLine($"{project.Name}  {project.Repository} ({project.Branch ?? "default branch"})  rules {project.Rules}"
                            + (project.RulesBranch is null ? "" : $" ({project.RulesBranch})"));
                    }

                    return 0;
                case ["show", var showName]:
                    var shown = ProjectSettings.Find(file, showName);
                    var shownConfig = YadeConfig.Load(shown.Rules, new List<RuleError>());
                    foreach (var line in ProjectDialog.Summary(shown, shownConfig.Gym.Models, shownConfig.DefaultModel))
                    {
                        output.WriteLine(line);
                    }

                    return 0;
                case ["add", var name] when options.TryGetValue("--repo", out var repo):
                    return AddWithoutDialog(file, name, repo, options, rules, rulesRoot ?? DefaultRulesRoot, output, environment, handler);
                case ["add"] or ["add", _] or ["edit", _]:
                    return Dialog(file, positional, options, output, input ?? Console.In, environment, handler, store, rules, rulesRoot ?? DefaultRulesRoot);
                case ["sync", var syncName]:
                    var synced = ProjectSettings.Find(file, syncName);
                    var branch = synced.RulesBranch ?? rules.CurrentBranch(synced.Rules)
                        ?? throw new InvalidOperationException($"{synced.Rules} is not a git repository on a branch");
                    output.WriteLine($"Rules of '{synced.Name}' ({branch}): {rules.Sync(synced.Rules, branch)}");
                    return 0;
                case ["remove", var removeName]:
                    output.WriteLine(ProjectSettings.Remove(file, removeName) ? $"Project '{removeName}' removed." : $"No project '{removeName}'.");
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

    /// <summary>Default folder for rule repositories cloned by YADE.</summary>
    public static string DefaultRulesRoot =>
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yade", "rules");

    private static (HttpClient Client, string SignIn) AzureClient(Func<string, string?> environment, HttpMessageHandler? handler)
    {
        var token = environment(AzureDevOpsHost.TokenVariable);
        var signIn = token is null ? "Windows sign-in" : AzureDevOpsHost.TokenVariable;
        return handler is null
            ? (new HttpClient(new HttpClientHandler { UseDefaultCredentials = token is null }), signIn)
            : (new HttpClient(handler, disposeHandler: false), signIn);
    }

    private static int Dialog(
        string file, List<string> positional, Dictionary<string, string> options, TextWriter output, TextReader input,
        Func<string, string?> environment, HttpMessageHandler? handler, IKeyStore? store, RuleRepository rules, string rulesRoot)
    {
        var existing = ProjectSettings.Load(file);
        var current = positional[0] == "edit" ? ProjectSettings.Find(file, positional[1]) : null;
        var (client, signIn) = AzureClient(environment, handler);
        using (client)
        {
            var token = environment(AzureDevOpsHost.TokenVariable);
            var dialog = new ProjectDialog(output, input,
                url => new AzureDevOpsHost(client, AzureDevOpsRepo.Parse(url), token, options.GetValueOrDefault("--api-version", AzureDevOpsHost.DefaultApiVersion)),
                signIn, rules, rulesRoot, Directory.GetCurrentDirectory(),
                () => LoadCatalog(options.GetValueOrDefault("--models-file"), environment, handler, store));
            try
            {
                var (project, gymModels, defaultModel) = dialog.Run(existing, current, positional.Count > 1 && current is null ? positional[1] : null);
                if (gymModels is not null)
                {
                    ProjectDialog.WriteGymModels(project.Rules, gymModels);
                }

                if (defaultModel is not null)
                {
                    ModelSelection.WriteDefault(project.Rules, defaultModel);
                }

                if (gymModels is not null || defaultModel is not null)
                {
                    output.WriteLine($"  {YadeConfig.FileName} in the rule folder updated (not committed).");
                }

                if (current is not null && !current.Name.Equals(project.Name, StringComparison.Ordinal))
                {
                    ProjectSettings.Remove(file, current.Name);
                }

                ProjectSettings.Save(file, project);
                output.WriteLine($"Saved in {file}.");
                output.WriteLine();
                output.WriteLine($"Next: yade rules list --project {project.Name}     (which rules need cases, measuring or release)");
                output.WriteLine($"      yade review prs --project {project.Name}     (open pull requests into {project.Branch ?? "the default branch"})");
                return 0;
            }
            catch (OperationCanceledException)
            {
                output.WriteLine();
                output.WriteLine("Cancelled, nothing saved.");
                return 1;
            }
        }
    }

    private static ModelCatalog? LoadCatalog(string? modelsFile, Func<string, string?> environment, HttpMessageHandler? handler, IKeyStore? store)
    {
        var path = ModelSettings.ResolvePath(modelsFile, environment);
        if (!File.Exists(path))
        {
            return null;
        }

        var settings = ModelSettings.Load(path);
        var key = ModelAccess.ReadKey(settings, environment, store);
        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        using var access = new ModelAccess(settings, http, key, environment);
        return access.Catalog();
    }

    private static int AddWithoutDialog(
        string file, string name, string repo, Dictionary<string, string> options, RuleRepository rules, string rulesRoot,
        TextWriter output, Func<string, string?> environment, HttpMessageHandler? handler)
    {
        _ = AzureDevOpsRepo.Parse(repo);
        var branch = options.GetValueOrDefault("--branch");
        if (branch is not null)
        {
            var (client, _) = AzureClient(environment, handler);
            using (client)
            {
                var host = new AzureDevOpsHost(client, AzureDevOpsRepo.Parse(repo), environment(AzureDevOpsHost.TokenVariable),
                    options.GetValueOrDefault("--api-version", AzureDevOpsHost.DefaultApiVersion));
                var (_, branches) = host.BranchesAsync().GetAwaiter().GetResult();
                if (!branches.Contains(branch, StringComparer.Ordinal))
                {
                    throw new InvalidOperationException($"--branch: branch '{branch}' not found in {repo}");
                }
            }
        }

        string folder;
        string? rulesBranch = options.GetValueOrDefault("--rules-branch");
        var rulesRepo = options.GetValueOrDefault("--rules-repo");
        if (rulesRepo is not null)
        {
            var (remoteDefault, remote) = rules.RemoteBranches(rulesRepo);
            rulesBranch ??= remoteDefault ?? "main";
            if (!remote.Contains(rulesBranch, StringComparer.Ordinal))
            {
                throw new InvalidOperationException($"--rules-branch: branch '{rulesBranch}' not found in {rulesRepo}");
            }

            folder = Path.GetFullPath(options.GetValueOrDefault("--rules") ?? Path.Join(rulesRoot, name));
            rules.CloneOrReuse(rulesRepo, rulesBranch, folder);
        }
        else
        {
            folder = Path.GetFullPath(options.GetValueOrDefault("--rules")
                ?? throw new ArgumentException("--rules <folder> or --rules-repo <url> is required"));
            if (!Directory.Exists(folder))
            {
                throw new InvalidOperationException($"rule repository folder not found: {folder}");
            }

            if (rulesBranch is not null && !rules.LocalBranches(folder).Contains(rulesBranch, StringComparer.Ordinal))
            {
                throw new InvalidOperationException($"--rules-branch: branch '{rulesBranch}' not found in {folder}");
            }
        }

        ProjectSettings.Save(file, new Project(name, repo, folder, branch, rulesRepo, rulesBranch));
        output.WriteLine($"Project '{name}' saved in {file}.");
        return 0;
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

        var usesRules = rest[0] is "rules" or "gym" or "stats" || (rest[0] == "review" && rest[1] is "run" or "overview" or "false-positive" or "missed");
        if (usesRules)
        {
            new RuleRepository(new GitRunner()).EnsureBranch(project.Rules, project.RulesBranch);
        }

        switch (rest[0])
        {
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

    /// <summary><c>yade rules list &lt;root&gt; [--active] [--plain]</c>: every rule with category, status, level, severity, cases, the last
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
        var loaded = RuleLoader.Load(root);
        var expected = ExpectedFindings.Load(root);
        var rows = loaded.Rules
            .Where(r => !activeOnly || (r.Enabled && r.Status is RuleStatus.Observe or RuleStatus.Released))
            .OrderBy(r => r.Category, StringComparer.Ordinal).ThenBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => RuleRow.Of(root, r, expected.For(r.Id)))
            .ToList();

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

        foreach (var error in loaded.Errors.Concat(expected.Errors))
        {
            output.WriteLine(error.ToString());
        }

        return loaded.IsValid && expected.Errors.Count == 0 ? 0 : 1;
    }

    /// <summary>Long titles are shortened in the console table only.</summary>
    private static string Clip(string text, int column) => column == 3 && text.Length > 48 ? text[..47] + "…" : text;

    /// <summary><c>2026-12-18 ✓ model-a</c> when a model passed, <c>2026-12-18 ✗ bad 0/1, good 2/2</c> when none did,
    /// <c>-</c> when the rule was never measured.</summary>
    private static string Measured(RuleRow row) => row.Measured is null ? "-"
        : row.Model is not null ? $"{row.Measured} ✓ {row.Model}"
        : $"{row.Measured} ✗ {row.Quality ?? "no model"}";

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");

    /// <summary>One line of <c>yade rules list</c>. Quality: of the proposed model (or the best one), how many bad cases
    /// were hit in enough runs and how many good cases stayed without finding.</summary>
    private sealed record RuleRow(
        string Id, string Title, string Category, string Status, bool InReview, string Level, string Severity, int Bad, int Good,
        string? Measured, string? Model, string? Quality, string Next)
    {
        public static RuleRow Of(string root, Rule rule, IReadOnlyList<TestCase> cases)
        {
            var bad = cases.Count(c => c.Expect == Expectation.Finding);
            var good = cases.Count - bad;
            string? measured = null, model = null, quality = null;
            try
            {
                var result = GymResults.Latest(root, rule.Id);
                measured = result.Started.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                model = result.Proposal;
                var shown = result.Models.FirstOrDefault(m => m.Id == result.Proposal)
                    ?? result.Models.OrderByDescending(m => Passed(m, result.RequiredHits)).FirstOrDefault();
                if (shown is not null)
                {
                    var badCases = shown.Cases.Where(c => c.Expect == Expectation.Finding).ToList();
                    var goodCases = shown.Cases.Where(c => c.Expect == Expectation.Clean).ToList();
                    var hit = badCases.Count(c => c.Hits >= result.RequiredHits);
                    var clean = goodCases.Count(c => c.Hits == 0);
                    quality = string.Create(CultureInfo.InvariantCulture, $"bad {hit}/{badCases.Count}, good {clean}/{goodCases.Count}");
                }
            }
            catch (InvalidOperationException)
            {
            }

            var next = rule.Status switch
            {
                RuleStatus.Draft when !rule.Enabled => "disabled",
                RuleStatus.Draft => bad == 0 || good == 0 ? "add cases" : "measure",
                RuleStatus.Observe => "release when it held up",
                RuleStatus.Released => "active",
                _ => "retired",
            };
            var inReview = rule.Enabled && rule.Status is RuleStatus.Observe or RuleStatus.Released;
            return new RuleRow(rule.Id, rule.Title, rule.Category, Name(rule.Status), inReview, string.Create(CultureInfo.InvariantCulture, $"{rule.Level}"), GymClassify.Name(rule.Severity),
                bad, good, measured, model, quality, next);
        }

        private static int Passed(StoredModel model, int requiredHits) =>
            model.Cases.Count(c => c.Expect == Expectation.Finding ? c.Hits >= requiredHits : c.Hits == 0);
    }

    private static string Name(RuleStatus status) => status switch
    {
        RuleStatus.Draft => "draft",
        RuleStatus.Observe => "observe",
        RuleStatus.Released => "released",
        _ => "deprecated",
    };
}
