using System.Globalization;

namespace Yade.Cli.Tests;

public class RulesValidateTests
{
    private static readonly string Root = FindRoot();

    private static (int ExitCode, string[] Lines) Run(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = CommandLine.Run(args, output);
        return (exitCode, output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    [Fact]
    public void Template_without_flag_only_shows_what_would_change()
    {
        var (exitCode, lines) = Run("rules", "template", Path.Join(Root, "demo"));

        Assert.Equal(0, exitCode);
        Assert.Equal("templates/rule.md  would be updated to the current rule format", lines[0]);
        Assert.Contains(lines, l => l.StartsWith("Categories without instructions: ", StringComparison.Ordinal));
        Assert.Equal("Nothing written; --write writes, --publish also commits and pushes.", lines[^1]);
        Assert.False(Directory.Exists(Path.Join(Root, "demo", "templates")));
        Assert.Equal(1, Run("rules", "template", Path.Join(Root, "demo"), "--force").ExitCode);
    }

    [Fact]
    public void Validate_warns_when_the_template_is_older_than_the_format()
    {
        var folder = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        try
        {
            foreach (var file in Directory.EnumerateFiles(Path.Join(Root, "demo"), "*", SearchOption.AllDirectories))
            {
                var target = Path.Join(folder, Path.GetRelativePath(Path.Join(Root, "demo"), file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }

            Assert.DoesNotContain(Run("rules", "validate", folder).Lines, l => l.StartsWith("Warning:", StringComparison.Ordinal));

            Directory.CreateDirectory(Path.Join(folder, "templates"));
            File.WriteAllText(Path.Join(folder, "templates", "rule.md"), "---\nid: XXX-000\n---\n\n## Objective\n");
            var (exitCode, lines) = Run("rules", "validate", folder);

            Assert.Equal(0, exitCode);
            Assert.Contains("Warning: templates/rule.md does not match the current rule format; run yade rules template --write (manager: Update template).", lines);

            Assert.Equal(0, Run("rules", "template", folder, "--write").ExitCode);
            Assert.DoesNotContain(Run("rules", "validate", folder).Lines, l => l.StartsWith("Warning:", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void Wiki_page_url_without_publish_is_a_usage_error()
    {
        var (exitCode, lines) = Run("rules", "wiki", Path.Join(Root, "demo"), "--page-url", "https://wiki.example.local/{id}");

        Assert.Equal(1, exitCode);
        Assert.StartsWith("usage: yade rules wiki <root> [--publish", Assert.Single(lines), StringComparison.Ordinal);
    }

    [Fact]
    public void Wiki_publish_outside_a_git_work_tree_fails()
    {
        var folder = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(folder);
        try
        {
            var (exitCode, lines) = Run("rules", "wiki", folder, "--publish");

            Assert.Equal(1, exitCode);
            Assert.EndsWith("is no git work tree; the wiki is published from the rule repository", Assert.Single(lines), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Demo_rules_are_listed_and_exit_code_is_0()
    {
        var (exitCode, lines) = Run("rules", "validate", Path.Join(Root, "demo"));

        Assert.Equal(0, exitCode);
        Assert.Equal(
            new[]
            {
                "DEMO-001  draft  L2  major  gpt-4.1-mini",
                "DEMO-002  draft  L1  minor  gpt-4.1-mini",
                "DEMO-003  observe  L3  critical  gpt-4.1",
                "DEMO-004  released  L2  minor  gpt-4.1-mini",
                "DEMO-005  deprecated  L2  minor  gpt-4.1-mini",
                "5 valid rules, 0 errors",
            },
            lines);
    }

    [Fact]
    public void Invalid_rules_are_all_reported_and_exit_code_is_1()
    {
        var (exitCode, lines) = Run("rules", "validate", Path.Join(Root, "demo", "invalid"));

        Assert.Equal(1, exitCode);
        var text = string.Join('\n', lines);
        Assert.Contains("rules/bad/missing-front-matter.md missing front matter", text, StringComparison.Ordinal);
        Assert.Contains("rules/bad/unknown-severity.md:6 severity: unknown value 'high' (expected critical, major, minor)", text, StringComparison.Ordinal);
        Assert.Contains("rules/bad/unknown-status.md:10 status: unknown value 'sharp' (expected draft, observe, released, deprecated)", text, StringComparison.Ordinal);
        Assert.Contains("rules/bad/disabled-but-released.md:10 enabled: false contradicts status: released", text, StringComparison.Ordinal);
        Assert.Contains("rules/bad/missing-section.md missing section 'Fail when'", text, StringComparison.Ordinal);
        Assert.Contains("rules/bad/duplicate-id-a.md:2 id: duplicate 'BAD-003' in rules/bad/duplicate-id-a.md, rules/bad/duplicate-id-b.md", text, StringComparison.Ordinal);
        Assert.Contains("rules/bad/duplicate-id-b.md:2 id: duplicate 'BAD-003'", text, StringComparison.Ordinal);
        Assert.EndsWith("0 valid rules, 7 errors", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_folder_exits_with_1()
    {
        var (exitCode, lines) = Run("rules", "validate", Path.Join(Root, "demo", "does-not-exist"));

        Assert.Equal(1, exitCode);
        Assert.StartsWith("Folder not found", lines[0], StringComparison.Ordinal);
    }

    public static TheoryData<string[]> UnknownCommands() => new()
    {
        Array.Empty<string>(),
        new[] { "rules" },
        new[] { "rules", "validate" },
        new[] { "other", "command", "x" },
    };

    [Theory]
    [MemberData(nameof(UnknownCommands))]
    public void Unknown_command_prints_usage_and_exits_with_2(string[] args)
    {
        var (exitCode, lines) = Run(args);

        Assert.Equal(2, exitCode);
        Assert.StartsWith("Usage:", lines[0], StringComparison.Ordinal);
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
