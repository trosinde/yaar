using System.Globalization;
using Yaar.Core;
using Yaar.Core.Cache;

namespace Yaar.Cli.Tests;

public sealed class ProjectDialogTests : IDisposable
{
    private const string Repo = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/orders";
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _rulesSource;
    private readonly GitRunner _git = new();
    private readonly FakeAzureDevOps _azure = new("file:///code", new string('a', 40), new string('b', 40));

    public ProjectDialogTests()
    {
        _rulesSource = Path.Join(_temp, "rules-source");
        var demo = Path.Join(FindRoot(), "demo");
        foreach (var file in Directory.EnumerateFiles(demo, "*", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(demo, f).StartsWith("invalid", StringComparison.Ordinal)))
        {
            var copy = Path.Join(_rulesSource, Path.GetRelativePath(demo, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        _git.Check(_rulesSource, "init", "--quiet", "-b", "main");
        _git.Check(_rulesSource, "config", "user.name", "YAAR Test");
        _git.Check(_rulesSource, "config", "user.email", "test@example.local");
        _git.Check(_rulesSource, "config", "commit.gpgsign", "false");
        _git.Check(_rulesSource, "add", "--all");
        _git.Check(_rulesSource, "commit", "--quiet", "-m", "rules");
        _git.Check(_rulesSource, "branch", "develop");
    }

    public void Dispose()
    {
        _azure.Dispose();
        foreach (var file in new DirectoryInfo(_temp).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(_temp, recursive: true);
    }

    private string RulesUrl => new Uri(_rulesSource).AbsoluteUri;

    private string ProjectsFile => Path.Join(_temp, "projects.json");

    private (int? Code, string Output) Run(string answers, params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader(answers);
        string[] all = [.. args, "--models-file", Path.Join(_temp, "no-models.json")];
        var code = ProjectsCommand.Run(all, output, n => n == "YAAR_PROJECTS" ? ProjectsFile : null, input, _azure,
            rulesRoot: Path.Join(_temp, "rules-root"));
        return (code, output.ToString());
    }

    private static string Lines(params string[] answers) => string.Join('\n', answers) + "\n";

    [Fact]
    public void Repository_is_accepted_when_pull_requests_fail()
    {
        _azure.PullRequestListFails = true;

        var (code, output) = Run(Lines("orders", Repo, "", RulesUrl, "", "", ""), "add");

        Assert.Equal(0, code);
        Assert.Contains("ok (Windows sign-in), default branch main; open pull requests not readable: Azure DevOps answered 500: broken list", output, StringComparison.Ordinal);
        Assert.Equal("main", ProjectSettings.Find(ProjectsFile, "orders").Branch);
    }

    [Fact]
    public void Complete_dialogue_with_rule_repository_by_url()
    {
        var (code, output) = Run(Lines("orders", Repo, "", RulesUrl, "", "", ""), "add");

        Assert.Equal(0, code);
        Assert.Contains("ok (Windows sign-in), default branch main, 1 open pull requests", output, StringComparison.Ordinal);
        Assert.Contains("cloned, on main", output, StringComparison.Ordinal);
        Assert.Contains("5 rules: 1 released, 1 observe, 2 draft; 0 errors; 1 with test cases", output, StringComparison.Ordinal);
        var project = ProjectSettings.Find(ProjectsFile, "orders");
        Assert.Equal("main", project.Branch);
        Assert.Equal(RulesUrl, project.RulesRepository);
        Assert.Equal("main", project.RulesBranch);
        Assert.Equal(Path.GetFullPath(Path.Join(_temp, "rules-root", "orders")), project.Rules);
        Assert.True(File.Exists(Path.Join(project.Rules, "rules", "code", "no-silent-catch.md")));
        Assert.Contains("Next: yaar rules list --project orders", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Wrong_branch_is_asked_again()
    {
        var (code, output) = Run(Lines("orders", Repo, "mian", "develop", RulesUrl, "develop", "", ""), "add");

        Assert.Equal(0, code);
        Assert.Contains("Not accepted: branch 'mian' not found; branches: develop, main", output, StringComparison.Ordinal);
        var project = ProjectSettings.Find(ProjectsFile, "orders");
        Assert.Equal("develop", project.Branch);
        Assert.Equal("develop", project.RulesBranch);
    }

    [Fact]
    public void Empty_name_cancels_and_saves_nothing()
    {
        var (code, output) = Run(Lines(""), "add");

        Assert.Equal(1, code);
        Assert.Contains("Cancelled, nothing saved.", output, StringComparison.Ordinal);
        Assert.False(File.Exists(ProjectsFile));
    }

    [Fact]
    public void No_at_the_summary_saves_nothing()
    {
        var (code, _) = Run(Lines("orders", Repo, "", RulesUrl, "", "", "n"), "add");

        Assert.Equal(1, code);
        Assert.False(File.Exists(ProjectsFile));
    }

    [Fact]
    public void Rule_repository_as_local_folder()
    {
        var (code, output) = Run(Lines("orders", Repo, "main", "", _rulesSource, "", ""), "add");

        Assert.Equal(0, code);
        var project = ProjectSettings.Find(ProjectsFile, "orders");
        Assert.Null(project.RulesRepository);
        Assert.Equal("main", project.RulesBranch);
        Assert.Equal(Path.GetFullPath(_rulesSource), project.Rules);
        Assert.Contains("Rules          (local folder)", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Edit_keeps_values_on_enter()
    {
        Run(Lines("orders", Repo, "", RulesUrl, "", "", ""), "add");
        var before = ProjectSettings.Find(ProjectsFile, "orders");

        var (code, output) = Run(Lines("", "", "", "", "", ""), "edit", "orders");

        Assert.Equal(0, code);
        Assert.Contains("reused, on main", output, StringComparison.Ordinal);
        Assert.Equal(before, ProjectSettings.Find(ProjectsFile, "orders"));
    }

    [Fact]
    public void Show_prints_the_project()
    {
        Run(Lines("orders", Repo, "", RulesUrl, "", "", ""), "add");

        var (code, output) = Run("", "show", "orders");

        Assert.Equal(0, code);
        Assert.Contains("Target branch  main", output, StringComparison.Ordinal);
        Assert.Contains("Gym models     model-a, model-b", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_with_options_needs_no_dialogue()
    {
        var (code, output) = Run("", "add", "orders", "--repo", Repo, "--branch", "main", "--rules-repo", RulesUrl, "--rules-branch", "develop");

        Assert.Equal(0, code);
        Assert.Contains("Project 'orders' saved", output, StringComparison.Ordinal);
        var project = ProjectSettings.Find(ProjectsFile, "orders");
        Assert.Equal("develop", project.RulesBranch);
        Assert.Equal("develop", new Yaar.Core.RuleRepository(_git).CurrentBranch(project.Rules));
    }

    [Fact]
    public void Add_with_unknown_branch_option_is_refused()
    {
        var (code, output) = Run("", "add", "orders", "--repo", Repo, "--branch", "nope", "--rules", _rulesSource);

        Assert.Equal(1, code);
        Assert.Contains("--branch: branch 'nope' not found", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Gym_models_are_written_into_yaar_json()
    {
        var folder = Path.Join(_temp, "models-test");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Join(folder, "yaar.json"), """{ "defaultModel": "model-a", "gym": { "minBadCases": 2 } }""");

        ProjectDialog.WriteGymModels(folder, ["model-b", "model-c"]);

        var config = YaarConfig.Load(folder, new List<RuleError>());
        Assert.Equal(new[] { "model-b", "model-c" }, config.Gym.Models);
        Assert.Equal(2, config.Gym.MinBadCases);
        Assert.Equal("model-a", config.DefaultModel);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }
}
