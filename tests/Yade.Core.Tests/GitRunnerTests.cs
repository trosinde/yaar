using Yade.Core.Cache;

namespace Yade.Core.Tests;

public class GitRunnerTests
{
    [Fact]
    public void Version_is_returned() =>
        Assert.StartsWith("git version", new GitRunner().Check(null, "--version"), StringComparison.Ordinal);

    [Fact]
    public void Failing_command_names_the_command()
    {
        using var temp = new TempRoot();

        var error = Assert.Throws<InvalidOperationException>(() => new GitRunner().Check(temp.Root, "rev-parse", "--verify", "no-such-ref"));

        Assert.StartsWith("git rev-parse --verify no-such-ref failed with exit code", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Arguments_are_not_run_by_a_shell()
    {
        using var temp = new TempRoot();

        var result = new GitRunner().Run(temp.Root, "rev-parse", "--verify", "x && echo injected");

        Assert.False(result.Succeeded);
        Assert.DoesNotContain("injected", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_command_is_reported()
    {
        var commands = new List<string>();

        new GitRunner(a => commands.Add(string.Join(' ', a))).Run(null, "--version");

        Assert.Equal(new[] { "--version" }, commands);
    }
}
