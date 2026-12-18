using System.Globalization;
using Yade.Core;
using Yade.Core.Gym;

namespace Yade.Application;

/// <summary>A project with the gym models and default model of its rule folder.</summary>
public sealed record ProjectDetails(Project Project, IReadOnlyList<string> GymModels, string? DefaultModel);

/// <summary>What <c>projects add</c> without dialogue saves. <paramref name="Rules"/> is the local rule folder, or with
/// <paramref name="RulesRepository"/> the working folder to clone into (default below <paramref name="RulesRoot"/>).</summary>
public sealed record ProjectRequest(
    string Name, string Repository, string? Branch, string? Rules, string? RulesRepository, string? RulesBranch, string RulesRoot,
    string? ApiVersion = null);

/// <summary>Result of synchronising a project's rule folder.</summary>
public sealed record ProjectSync(Project Project, string Branch, string Result);

/// <summary>What <c>projects add|edit</c> checks in a rule folder before saving.</summary>
public sealed record RuleFolderCheck(int Rules, int Released, int Observe, int Draft, int Errors, int WithCases, IReadOnlyList<string> FirstErrors);

/// <summary>One rule in the rule overview. Quality: of the proposed model (or the best one), how many bad cases were hit
/// in enough runs and how many good cases stayed without finding.</summary>
public sealed record RuleRow(
    string Id, string Title, string Category, string Status, bool InReview, string Level, string Severity, int Bad, int Good,
    string? Measured, string? Model, string? Quality, string Next);

/// <summary>The rule overview: rows and the problems found while reading rules and cases.</summary>
public sealed record RulesOverview(IReadOnlyList<RuleRow> Rows, IReadOnlyList<string> Errors, bool IsValid);

/// <summary>Projects (name, code repository, rule folder) per user, and the rule overview (change
/// add-guided-project-setup, decision 25).</summary>
public sealed class ProjectService(YadeEnvironment environment)
{
    private readonly YadeEnvironment _environment = environment ?? throw new ArgumentNullException(nameof(environment));

    /// <summary>Default folder for rule repositories cloned by YADE.</summary>
    public static string DefaultRulesRoot =>
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yade", "rules");

    /// <summary>Clone, branches and sync of rule repositories.</summary>
    public RuleRepository Rules => new(_environment.Git);

    /// <summary>The projects file: the option, else <c>YADE_PROJECTS</c>, else the default file.</summary>
    public string ProjectsFile(string? option) => ProjectSettings.ResolvePath(option, _environment.Variables);

    public static IReadOnlyList<Project> List(string file) => ProjectSettings.Load(file);

    public static Project Find(string file, string name) => ProjectSettings.Find(file, name);

    public static ProjectDetails Details(string file, string name)
    {
        var project = ProjectSettings.Find(file, name);
        var config = RuleConfigFile.Load(project.Rules);
        return new ProjectDetails(project, config.Gym.Models, config.DefaultModel);
    }

    /// <summary>Checks the target branch, clones or checks the rule folder and saves the project.</summary>
    public Project Add(string file, ProjectRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = Yade.Core.Review.AzureDevOpsRepo.Parse(request.Repository);
        if (request.Branch is not null)
        {
            using var azure = _environment.ConnectAzure(request.ApiVersion);
            var (_, branches) = azure.Host(request.Repository).BranchesAsync().GetAwaiter().GetResult();
            if (!branches.Contains(request.Branch, StringComparer.Ordinal))
            {
                throw new InvalidOperationException($"--branch: branch '{request.Branch}' not found in {request.Repository}");
            }
        }

        var rules = Rules;
        string folder;
        var rulesBranch = request.RulesBranch;
        if (request.RulesRepository is { } rulesRepo)
        {
            var (remoteDefault, remote) = rules.RemoteBranches(rulesRepo);
            rulesBranch ??= remoteDefault ?? "main";
            if (!remote.Contains(rulesBranch, StringComparer.Ordinal))
            {
                throw new InvalidOperationException($"--rules-branch: branch '{rulesBranch}' not found in {rulesRepo}");
            }

            folder = Path.GetFullPath(request.Rules ?? Path.Join(request.RulesRoot, request.Name));
            rules.CloneOrReuse(rulesRepo, rulesBranch, folder);
        }
        else
        {
            folder = Path.GetFullPath(request.Rules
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

        var project = new Project(request.Name, request.Repository, folder, request.Branch, request.RulesRepository, rulesBranch);
        ProjectSettings.Save(file, project);
        return project;
    }

    /// <summary>Saves the result of the guided dialogue: writes the chosen gym and default models into <c>yade.json</c>
    /// (not committed), replaces a renamed project and saves it. Returns true when <c>yade.json</c> changed.</summary>
    public static bool Save(string file, Project project, Project? replaced, IReadOnlyList<string>? gymModels, string? defaultModel)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (gymModels is not null)
        {
            RuleConfigFile.WriteGymModels(project.Rules, gymModels);
        }

        if (defaultModel is not null)
        {
            RuleConfigFile.WriteDefaultModel(project.Rules, defaultModel);
        }

        if (replaced is not null && !replaced.Name.Equals(project.Name, StringComparison.Ordinal))
        {
            ProjectSettings.Remove(file, replaced.Name);
        }

        ProjectSettings.Save(file, project);
        return gymModels is not null || defaultModel is not null;
    }

    /// <summary>Brings the project's rule folder to the newest commit of its rule branch.</summary>
    public ProjectSync Sync(string file, string name)
    {
        var project = ProjectSettings.Find(file, name);
        var rules = Rules;
        var branch = project.RulesBranch ?? rules.CurrentBranch(project.Rules)
            ?? throw new InvalidOperationException($"{project.Rules} is not a git repository on a branch");
        return new ProjectSync(project, branch, rules.Sync(project.Rules, branch));
    }

    public static bool Remove(string file, string name) => ProjectSettings.Remove(file, name);

    /// <summary>Stops when the rule folder is not on the project's rule branch.</summary>
    public void EnsureRulesBranch(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        Rules.EnsureBranch(project.Rules, project.RulesBranch);
    }

    /// <summary>Counts the rules of a folder by status, with errors and test cases.</summary>
    public static RuleFolderCheck CheckRules(string folder)
    {
        var loaded = RuleLoader.Load(folder);
        var cases = ExpectedFindings.Load(folder);
        var errors = loaded.Errors.Concat(cases.Errors).ToList();
        return new RuleFolderCheck(
            loaded.Rules.Count,
            loaded.Rules.Count(r => r.Status == RuleStatus.Released),
            loaded.Rules.Count(r => r.Status == RuleStatus.Observe),
            loaded.Rules.Count(r => r.Status == RuleStatus.Draft),
            errors.Count,
            loaded.Rules.Count(r => cases.For(r.Id).Count > 0),
            errors.Take(5).Select(e => e.ToString()).ToList());
    }

    /// <summary>Every rule with category, status, level, severity, cases, the last measurement and the next step;
    /// <paramref name="activeOnly"/> only observe and released rules in review.</summary>
    public static RulesOverview Overview(string root, bool activeOnly)
    {
        var loaded = RuleLoader.Load(root);
        var expected = ExpectedFindings.Load(root);
        var rows = loaded.Rules
            .Where(r => !activeOnly || (r.Enabled && r.Status is RuleStatus.Observe or RuleStatus.Released))
            .OrderBy(r => r.Category, StringComparer.Ordinal).ThenBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => Row(root, r, expected.For(r.Id)))
            .ToList();
        return new RulesOverview(rows, loaded.Errors.Concat(expected.Errors).Select(e => e.ToString()).ToList(),
            loaded.IsValid && expected.Errors.Count == 0);
    }

    private static RuleRow Row(string root, Rule rule, IReadOnlyList<TestCase> cases)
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
            // Never measured: the row shows no measurement.
            measured = null;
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
        return new RuleRow(rule.Id, rule.Title, rule.Category, StatusName(rule.Status), inReview, string.Create(CultureInfo.InvariantCulture, $"{rule.Level}"),
            GymClassify.Name(rule.Severity), bad, good, measured, model, quality, next);
    }

    private static int Passed(StoredModel model, int requiredHits) =>
        model.Cases.Count(c => c.Expect == Expectation.Finding ? c.Hits >= requiredHits : c.Hits == 0);

    /// <summary>Name of a status as written in rule files.</summary>
    public static string StatusName(RuleStatus status) => status switch
    {
        RuleStatus.Draft => "draft",
        RuleStatus.Observe => "observe",
        RuleStatus.Released => "released",
        _ => "deprecated",
    };
}
