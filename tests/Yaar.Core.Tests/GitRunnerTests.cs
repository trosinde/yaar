using Yaar.Core.Cache;

namespace Yaar.Core.Tests;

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

    [Fact]
    public void A_command_that_hangs_is_ended_at_the_time_limit()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var error = Assert.Throws<InvalidOperationException>(() =>
            new GitRunner { Timeout = TimeSpan.FromSeconds(1) }.Run(null, "-c", "alias.wait=!sleep 60", "wait"));

        Assert.Contains("was ended after", error.Message, StringComparison.Ordinal);
        Assert.Contains(GitRunner.TimeoutVariable, error.Message, StringComparison.Ordinal);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), watch.Elapsed.ToString());
    }

    [Fact]
    public void A_stop_ends_a_command_that_waits_for_the_server_and_starts_no_other()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var git = new GitRunner { Cancel = stop.Token };
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(() => git.Run(null, "-c", "protocol.ext.allow=always", "ls-remote", "ext::sleep 60"));
        Assert.ThrowsAny<OperationCanceledException>(() => git.Run(null, "--version"));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), watch.Elapsed.ToString());
    }

    [Fact]
    public void A_stop_lets_a_command_that_changes_a_folder_finish()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var result = new GitRunner { Cancel = stop.Token }.Run(null, "-c", "alias.work=!sleep 1 && echo finished", "work");

        Assert.Equal("finished", result.Output);
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData("5", 5)]
    public void The_time_limit_comes_from_the_environment(string? value, int minutes) =>
        Assert.Equal(TimeSpan.FromMinutes(minutes), GitRunner.ReadTimeout(value));

    [Theory]
    [InlineData("0")]
    [InlineData("soon")]
    public void A_time_limit_that_is_no_number_of_minutes_is_refused(string value) =>
        Assert.Contains(GitRunner.TimeoutVariable, Assert.Throws<InvalidOperationException>(() => GitRunner.ReadTimeout(value)).Message, StringComparison.Ordinal);
}
