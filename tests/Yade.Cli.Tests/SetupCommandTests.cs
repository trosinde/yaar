using System.Globalization;

namespace Yade.Cli.Tests;

public sealed class SetupCommandTests : IDisposable
{
    private readonly string _temp = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public SetupCommandTests() => Directory.CreateDirectory(Path.Join(_temp, "rules"));

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    private (int? Code, string Output) Run(string answers)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var input = new StringReader(answers);
        var code = SetupCommand.Run(
            ["--skills-dir", Path.Join(_temp, "skills"), "--models-file", Path.Join(_temp, "models.json"),
             "--projects-file", Path.Join(_temp, "projects.json"), "--no-path"],
            output, input, _ => null);
        return (code, output.ToString());
    }

    [Fact]
    public void Skills_ship_next_to_yade() =>
        Assert.True(File.Exists(Path.Join(AppContext.BaseDirectory, "skills", "yade-gym", "SKILL.md")));

    [Fact]
    public void Setup_installs_skills_and_writes_settings_and_project()
    {
        var answers = string.Join('\n', "https://llm.example.local/v1", "demo",
            "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app", Path.Join(_temp, "rules")) + "\n";

        var (code, output) = Run(answers);

        Assert.Equal(0, code);
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yade-gym", "SKILL.md")));
        Assert.True(File.Exists(Path.Join(_temp, "skills", "yade-review", "SKILL.md")));
        Assert.Contains("\"baseUrl\": \"https://llm.example.local/v1\"", File.ReadAllText(Path.Join(_temp, "models.json")), StringComparison.Ordinal);
        Assert.Contains("\"name\": \"demo\"", File.ReadAllText(Path.Join(_temp, "projects.json")), StringComparison.Ordinal);
        Assert.Contains("Done.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_answers_skip_settings_and_project()
    {
        var (code, output) = Run("\n\n");

        Assert.Equal(0, code);
        Assert.False(File.Exists(Path.Join(_temp, "models.json")));
        Assert.False(File.Exists(Path.Join(_temp, "projects.json")));
        Assert.Contains("Project skipped", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Second_run_keeps_existing_settings()
    {
        Run(string.Join('\n', "https://llm.example.local/v1", "demo",
            "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app", Path.Join(_temp, "rules")) + "\n");

        var (code, output) = Run("");

        Assert.Equal(0, code);
        Assert.Contains("(kept)", output, StringComparison.Ordinal);
        Assert.Contains("(kept; yade projects lists them)", output, StringComparison.Ordinal);
    }
}
