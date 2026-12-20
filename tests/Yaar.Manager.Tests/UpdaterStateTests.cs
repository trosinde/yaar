using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Update footer, questions and the wait for running work (task 6.3).</summary>
public sealed class UpdaterStateTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    [Fact]
    public async Task Portable_build_never_checks()
    {
        var feed = new FakeUpdates("0.4.0", installed: false) { Next = "0.5.0" };
        var updates = new UpdateViewModel(feed, _manager.Shell, () => 0);

        await updates.CheckAsync(TestContext.Current.CancellationToken);

        Assert.Equal("v0.4.0 · Portable", updates.Footer);
        Assert.Null(feed.AskedPrerelease);
        Assert.False(updates.CheckCommand.CanExecute(null));
    }

    [Fact]
    public async Task Footer_shows_up_to_date_available_and_error()
    {
        var feed = new FakeUpdates("0.4.0", installed: true);
        var updates = new UpdateViewModel(feed, _manager.Shell, () => 0);

        await updates.CheckAsync(TestContext.Current.CancellationToken);
        Assert.Equal("v0.4.0 · up to date", updates.Footer);

        feed.Next = "0.5.0";
        await updates.CheckAsync(TestContext.Current.CancellationToken);
        Assert.Equal("v0.4.0 · Update to 0.5.0 available", updates.Footer);

        feed.Fail = true;
        await updates.CheckAsync(TestContext.Current.CancellationToken);
        Assert.Equal("v0.4.0 · Updates: error", updates.Footer);
    }

    [Fact]
    public async Task Prerelease_channel_is_passed_to_the_feed()
    {
        var feed = new FakeUpdates("0.4.0", installed: true);
        var updates = new UpdateViewModel(feed, _manager.Shell, () => 0) { Prerelease = true };

        await updates.CheckAsync(TestContext.Current.CancellationToken);

        Assert.True(feed.AskedPrerelease);
    }

    [Fact]
    public async Task Update_asks_first_and_installs_only_on_yes()
    {
        var feed = new FakeUpdates("0.4.0", installed: true) { Next = "0.5.0" };
        var updates = new UpdateViewModel(feed, _manager.Shell, () => 0);
        await updates.CheckAsync(TestContext.Current.CancellationToken);

        _manager.Shell.Answer = false;
        Assert.False(await updates.UpdateAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, feed.Applied);

        _manager.Shell.Answer = true;
        Assert.True(await updates.UpdateAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, feed.Applied);
        Assert.Equal("YAAR 0.5.0 is available (installed: 0.4.0). Update now? The manager restarts.", _manager.Shell.Questions[0]);
    }

    [Fact]
    public async Task Update_waits_until_running_work_is_done()
    {
        var running = 2;
        var feed = new FakeUpdates("0.4.0", installed: true) { Next = "0.5.0" };
        var updates = new UpdateViewModel(feed, _manager.Shell, () => running);
        await updates.CheckAsync(TestContext.Current.CancellationToken);

        var update = updates.UpdateAsync(TestContext.Current.CancellationToken, TimeSpan.FromMilliseconds(10));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(0, feed.Applied);
        running = 0;

        Assert.True(await update);
        Assert.Equal(1, feed.Applied);
        Assert.Equal("2 runs in progress – update when they are done?", _manager.Shell.Questions[1]);
    }

    [Fact]
    public async Task Update_runs_as_a_job_with_the_download_as_its_step()
    {
        var jobs = _manager.Context().Jobs;
        var feed = new FakeUpdates("0.4.0", installed: true) { Next = "0.5.0" };
        var updates = new UpdateViewModel(feed, _manager.Shell, () => 0, jobs: jobs);
        await updates.CheckAsync(TestContext.Current.CancellationToken);
        _manager.Shell.Answer = true;

        Assert.True(await updates.UpdateAsync(TestContext.Current.CancellationToken));

        var job = Assert.Single(jobs.Jobs);
        Assert.Equal(("Update to 0.5.0", "installing …", "done"), (job.Name, job.Step, job.Status));
    }

    [Fact]
    public void Log_folder_is_offered_in_about()
    {
        var log = new Yaar.Application.DiagnosticLog(Path.Join(_manager.Root, "logs"), "manager");
        var updates = new UpdateViewModel(new FakeUpdates("0.4.0", installed: false), _manager.Shell, () => 0, log: log);

        updates.OpenLogsCommand.Execute(null);

        Assert.Equal(new[] { log.Folder }, _manager.Shell.Opened);
    }
}
