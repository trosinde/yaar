using System.Globalization;
using System.IO.Compression;

namespace Yaar.Application.Tests;

/// <summary>Settings › AI assistants (change add-assistant-setup) on a temporary home folder with the skills of the repository.</summary>
public sealed class AssistantSetupServiceTests : IDisposable
{
    private readonly string _home = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public void Dispose()
    {
        if (Directory.Exists(_home))
        {
            Directory.Delete(_home, recursive: true);
        }
    }

    private AssistantSetupService Service() => new(_home, Path.Join(RepositoryRoot(), "skills"));

    [Fact]
    public void Cards_show_three_tools_and_where_each_side_reads_skills()
    {
        var cards = Service().Cards();

        Assert.Equal(new[] { "Claude", "GitHub Copilot", "OpenCode" }, cards.Select(c => c.Tool));
        Assert.Equal(Path.Join(_home, ".claude", "skills"), cards[0].Cli.Folder);
        Assert.Equal("zip", cards[0].Desktop.State);
        Assert.Equal(Path.Join(_home, ".copilot", "skills"), cards[1].Desktop.Folder);
        Assert.Equal(Path.Join(_home, ".agents", "skills"), cards[2].Cli.Folder);
        Assert.All(cards.SelectMany(c => new[] { c.Cli, c.Desktop }).Where(s => s.Folder is not null), s => Assert.Equal("not set up", s.State));
    }

    [Fact]
    public void Set_up_changes_only_yaar_folders_and_remove_keeps_other_skills()
    {
        var service = Service();
        var other = Path.Join(service.ClaudeFolder, "my-own-skill");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Join(other, "SKILL.md"), "own");

        var count = service.SetUp(service.ClaudeFolder);

        Assert.True(count > 5);
        Assert.Equal("set up", service.Cards()[0].Cli.State);
        Assert.Equal(count, service.Remove(service.ClaudeFolder));
        Assert.True(File.Exists(Path.Join(other, "SKILL.md")));
        Assert.Throws<ArgumentException>(() => service.SetUp(Path.Join(_home, "elsewhere")));
    }

    [Fact]
    public void An_update_reaches_every_folder_that_has_the_skills()
    {
        var service = Service();
        Directory.CreateDirectory(Path.Join(service.CopilotFolder, "yaar-review"));
        File.WriteAllText(Path.Join(service.CopilotFolder, "yaar-review", "SKILL.md"), "old");

        var written = service.UpdateWhereSetUp();

        Assert.Equal(new[] { service.OpenCodeFolder, service.CopilotFolder }, written);
        Assert.Equal("set up", service.Cards()[1].Cli.State);
        Assert.Equal("not set up", service.Cards()[0].Cli.State);
    }

    [Fact]
    public void Prompt_and_command_hold_no_secret_and_zips_hold_one_skill_each()
    {
        var service = Service();
        var prompt = service.SetupPrompt(service.ClaudeFolder);
        var command = service.Command(service.ClaudeFolder);

        Assert.Contains(AssistantSetupService.TestQuestion, prompt, StringComparison.Ordinal);
        Assert.Contains("yaar-", command, StringComparison.Ordinal);
        Assert.DoesNotContain("KEY", prompt + command, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", prompt + command, StringComparison.OrdinalIgnoreCase);

        var zips = service.SaveZips(Path.Join(_home, "zips"));

        Assert.NotEmpty(zips);
        using var archive = ZipFile.OpenRead(zips[0]);
        var name = Path.GetFileNameWithoutExtension(zips[0]);
        Assert.Contains(archive.Entries, e => e.FullName == name + "/SKILL.md");
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }
}
