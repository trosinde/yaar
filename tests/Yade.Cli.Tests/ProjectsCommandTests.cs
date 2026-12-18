using System.Globalization;

namespace Yade.Cli.Tests;

public sealed class ProjectsCommandTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _file;

    public ProjectsCommandTests()
    {
        Directory.CreateDirectory(Path.Join(_temp, "rules"));
        _file = Path.Join(_temp, "projects.json");
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private string? Environment(string name) => name == "YADE_PROJECTS" ? _file : null;

    private (int? Code, string Output) Run(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var code = ProjectsCommand.Run(args, output, Environment);
        return (code, output.ToString().Trim());
    }

    [Fact]
    public void Add_list_and_remove()
    {
        Assert.StartsWith("No projects yet. Add one: yade projects add", Run().Output, StringComparison.Ordinal);

        var (code, _) = Run("add", "demo", "--repo", "https://devops.example.local/tfs/C/Demo/_git/app", "--rules", Path.Join(_temp, "rules"));

        Assert.Equal(0, code);
        Assert.Equal($"demo  https://devops.example.local/tfs/C/Demo/_git/app (default branch)  rules {Path.Join(_temp, "rules")}", Run().Output);
        Assert.Equal("Project 'demo' removed.", Run("remove", "demo").Output);
    }

    [Fact]
    public void Missing_rule_folder_is_refused()
    {
        var (code, output) = Run("add", "demo", "--repo", "https://devops.example.local/tfs/C/Demo/_git/app", "--rules", Path.Join(_temp, "missing"));

        Assert.Equal(1, code);
        Assert.StartsWith("error: rule repository folder not found", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Project_option_fills_rule_folder_and_repository()
    {
        Run("add", "demo", "--repo", "https://devops.example.local/tfs/C/Demo/_git/app", "--rules", Path.Join(_temp, "rules"));
        var rules = Path.Join(_temp, "rules");

        Assert.Equal(new[] { "gym", "measure", rules, "DEMO-001" }, ProjectsCommand.Expand(["gym", "measure", "DEMO-001", "--project", "demo"], Environment));
        Assert.Equal(new[] { "rules", "list", rules }, ProjectsCommand.Expand(["rules", "list", "--project", "demo"], Environment));
        Assert.Equal(
            new[] { "review", "run", rules, "--pr", "42", "--repo", "https://devops.example.local/tfs/C/Demo/_git/app" },
            ProjectsCommand.Expand(["review", "run", "--project", "demo", "--pr", "42"], Environment));
        Assert.Equal(
            new[] { "review", "prs", "--repo", "https://devops.example.local/tfs/C/Demo/_git/app" },
            ProjectsCommand.Expand(["review", "prs", "--project", "demo"], Environment));
    }

    [Fact]
    public void Rules_list_shows_status_cases_and_next_step()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var demo = Path.Join(FindRoot(), "demo");

        var code = ProjectsCommand.ListRules(demo, output);

        Assert.Equal(0, code);
        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.StartsWith("DEMO-001  draft  L2  major  cases 1 bad / 2 good  not measured  next: measure", lines[0], StringComparison.Ordinal);
        Assert.Contains("next: add cases", lines[1], StringComparison.Ordinal);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yade.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yade.slnx not found above the test output.");
    }
}
