using Yaar.Application;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>The jobs list and the steps of long jobs (change add-manager-progress).</summary>
public sealed class JobsTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    [Fact]
    public async Task Step_start_and_stop_of_a_job()
    {
        var jobs = _manager.Context().Jobs;
        using var started = new ManualResetEventSlim();
        var run = jobs.Run("Long", (step, token) =>
        {
            step.Report("1 of 3");
            started.Set();
            token.WaitHandle.WaitOne(TimeSpan.FromSeconds(30));
            token.ThrowIfCancellationRequested();
            return 0;
        }, canStop: true);
        started.Wait(TestContext.Current.CancellationToken);

        var job = Assert.Single(jobs.Jobs);
        Assert.Equal(("1 of 3", "running"), (job.Step, job.Status));
        Assert.Matches(@"^\d\d:\d\d:\d\d$", job.StartedText);
        Assert.True(job.StopCommand.CanExecute(null));

        job.StopCommand.Execute(null);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);

        Assert.Equal("stopped", job.Status);
        Assert.Null(job.Error);
        Assert.False(job.StopCommand.CanExecute(null));
        Assert.Equal(0, jobs.Running);
    }

    [Fact]
    public async Task Jobs_without_stop_offer_none()
    {
        var jobs = _manager.Context().Jobs;

        await jobs.Run("Short", (_, _) => 1);

        Assert.False(Assert.Single(jobs.Jobs).StopCommand.CanExecute(null));
    }

    [Fact]
    public async Task Failed_job_stays_in_the_list_and_counts_until_cleared()
    {
        var context = _manager.Context();
        var main = new MainViewModel(context, new UpdateViewModel(new FakeUpdates("0.6.0", installed: false), _manager.Shell, () => 0));

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.Jobs.Run<int>("Sync rules of demo", (_, _) => throw new InvalidOperationException("remote not reachable")));

        Assert.Equal("1 failed", main.JobsText);
        Assert.True(main.HasJobs);
        Assert.Equal("remote not reachable", Assert.Single(context.Jobs.Jobs).Error);
        main.ToggleJobsCommand.Execute(null);
        Assert.True(main.JobsOpen);

        main.ClearDoneJobsCommand.Execute(null);
        Assert.Equal("", main.JobsText);
        Assert.False(main.HasJobs);
    }

    [Fact]
    public async Task Ring_is_filled_when_every_running_job_knows_its_amount_and_spins_otherwise()
    {
        var context = _manager.Context();
        var main = new MainViewModel(context, new UpdateViewModel(new FakeUpdates("0.6.0", installed: false), _manager.Shell, () => 0));
        using var known = new ManualResetEventSlim();
        using var unknown = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();

        // The jobs wait for the test, not for a clock: with a timeout a busy runner could end the first job before the
        // second one started, and the ring counted one job (release v0.1.0-rc6). "finally" lets them end on a failure.
        Task<int> review = Task.FromResult(0), sync = Task.FromResult(0);
        try
        {
            review = context.Jobs.Run("Review #42", (step, token) =>
            {
                step.Report("#42 · 3 of 4 rules", 0.75);
                known.Set();
                release.Wait(token);
                return 0;
            });
            known.Wait(TestContext.Current.CancellationToken);
            Assert.Equal(("1 running · 75 %", 0.75, false), (main.RingText, main.RingValue, main.RingSpins));
            Assert.Equal("75 %", context.Jobs.Jobs[0].Percent);

            sync = context.Jobs.Run("Sync rules of demo", (step, token) =>
            {
                step.Report("fetching …");
                unknown.Set();
                release.Wait(token);
                return 0;
            });
            unknown.Wait(TestContext.Current.CancellationToken);
            Assert.Equal(("2 running", true), (main.RingText, main.RingSpins));
            Assert.False(context.Jobs.Jobs[1].HasFraction);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(review, sync);
        Assert.Equal(("", false, 1d), (main.RingText, main.RingSpins, context.Jobs.Jobs[0].Fraction!.Value));
    }

    [Theory]
    [InlineData(0, null, "")]
    [InlineData(1, null, "1 running")]
    [InlineData(2, 0.454, "2 running · 45 %")]
    public void Ring_summary(int running, double? fraction, string text) =>
        Assert.Equal(text, MainViewModel.RingSummary(running, fraction));

    [Theory]
    [InlineData(0, 0, "")]
    [InlineData(2, 0, "2 running")]
    [InlineData(2, 1, "2 running · 1 failed")]
    public void Jobs_summary(int running, int failed, string text) =>
        Assert.Equal(text, MainViewModel.JobsSummary(running, failed));

    [Fact]
    public void Measurement_step_shows_calls_and_time_left()
    {
        var finished = new GymRunFinished(null!, 12, 40, TimeSpan.FromMinutes(2));

        Assert.Equal("12 / 40 calls · about 2 min left", MeasurementViewModel.StepOf(finished));
        Assert.Equal("fetching app …", MeasurementViewModel.StepOf(new GymCacheMessage("fetching app …")));
    }
}
