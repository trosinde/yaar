using System.Globalization;

namespace Yaar.Cli.Tests;

public sealed class ProjectsCommandTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
    private readonly string _file;

    public ProjectsCommandTests()
    {
        Directory.CreateDirectory(Path.Join(_temp, "rules"));
        _file = Path.Join(_temp, "projects.json");
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private string? Environment(string name) => name == "YAAR_PROJECTS" ? _file : null;

    private (int? Code, string Output) Run(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var code = ProjectsCommand.Run(args, output, Environment);
        return (code, output.ToString().Trim());
    }

    [Fact]
    public void Add_list_and_remove()
    {
        Assert.StartsWith("No projects yet. Add one: yaar projects add", Run().Output, StringComparison.Ordinal);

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

        var code = ProjectsCommand.ListRules(demo, output, ["--plain"]);

        Assert.Equal(0, code);
        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.StartsWith("DEMO-001  code  draft  L2  major  cases 1 bad / 2 good  not measured  next: measure", lines[0], StringComparison.Ordinal);
        Assert.Contains("next: add cases", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Rules_list_is_one_table_with_category_and_numbers()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var demo = Path.Join(FindRoot(), "demo");

        var code = ProjectsCommand.ListRules(demo, output);

        Assert.Equal(0, code);
        var text = output.ToString();
        Assert.DoesNotContain("### ", text, StringComparison.Ordinal);
        Assert.Single(text.Split('\n'), l => l.StartsWith("| # |", StringComparison.Ordinal));
        Assert.Contains("| # | Rule | Category | Title | Status | In review | Level | Severity | Cases bad / good | Measured | Next |", text, StringComparison.Ordinal);
        var rows = text.Split('\n', StringSplitOptions.TrimEntries)
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal) && !l.StartsWith("| #", StringComparison.Ordinal))
            .Select(l => l.Split('|', StringSplitOptions.TrimEntries))
            .ToList();
        Assert.Equal(Enumerable.Range(1, rows.Count).Select(n => n.ToString(CultureInfo.InvariantCulture)), rows.Select(r => r[1]));
        Assert.Contains(rows, r => r[2] == "DEMO-001" && r[3] == "code" && r[5] == "draft" && r[6] == "no" && r[7] == "L2" && r[8] == "major" && r[10] == "-" && r[11] == "measure");
        Assert.Contains(rows, r => r[2] == "DEMO-003" && r[3] == "resources" && r[6] == "yes");
        Assert.Equal(rows.Select(r => r[3]).Order(StringComparer.Ordinal), rows.Select(r => r[3]));
    }

    [Fact]
    public void Rules_list_active_keeps_only_rules_in_review()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal(0, ProjectsCommand.ListRules(Path.Join(FindRoot(), "demo"), output, ["--active", "--plain"]));
        var lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(new[] { "DEMO-003", "DEMO-004" }, lines.Select(l => l.Split("  ")[0]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Rules_list_on_a_console_is_a_framed_table()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal(0, ProjectsCommand.ListRules(Path.Join(FindRoot(), "demo"), output, aligned: true));

        var lines = output.ToString().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.StartsWith("+---+----------+-", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("| # | Rule     | Category  | Title", lines[1], StringComparison.Ordinal);
        Assert.Equal(lines[0], lines[2]);
        Assert.StartsWith("| 1 | DEMO-001 | code      | ", lines[3], StringComparison.Ordinal);
        var end = lines.FindIndex(3, l => l.StartsWith('+'));
        Assert.Equal(lines[0], lines[end]);
        Assert.All(lines.Take(end + 1), l => Assert.Equal(lines[0].Length, l.Length));
        var status = lines[1].IndexOf("Status", StringComparison.Ordinal);
        Assert.Equal("draft", lines[3][status..].Split(' ')[0]);
    }

    [Fact]
    public void Rules_list_rejects_unknown_option()
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        Assert.Equal(2, ProjectsCommand.ListRules(Path.Join(FindRoot(), "demo"), output, ["--json"]));
        Assert.Contains("unknown option --json", output.ToString(), StringComparison.Ordinal);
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
