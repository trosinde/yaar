using Yaar.Application;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Automation of the manager (change add-manager-automation): schedule, polling, pause, posting per author and
/// notifications, end to end with a local git repository, a fake Azure DevOps and fake models.</summary>
public sealed class AutomationTests : IDisposable
{
    private readonly TestManager _manager = new();
    private readonly FakeTasks _tasks = new();
    private readonly FakeNotifier _notifier = new();

    public void Dispose() => _manager.Dispose();

    private async Task<(MainViewModel Main, ManagerContext Context)> Main()
    {
        var context = _manager.Context();
        context.ScheduledTasks = _tasks;
        context.Notifier = _notifier;
        var main = new MainViewModel(context, new UpdateViewModel(new FakeUpdates("0.7.0", installed: false), _manager.Shell, () => 0));
        await main.Picker.Loading;
        return (main, context);
    }

    [Fact]
    public async Task Schedule_goes_into_the_task_scheduler_and_out_again()
    {
        _manager.WithModels().WithProject("demo");
        var (main, _) = await Main();

        main.Automation.Save(new AutomationSettings(Scheduled: true, Times: "13:10, 7:10"));
        Assert.Equal(new[] { new TimeOnly(7, 10), new TimeOnly(13, 10) }, _tasks.Times);

        main.Automation.Save(main.Automation.Settings with { Scheduled = false });
        Assert.Equal(1, _tasks.Removed);
        Assert.Throws<ArgumentException>(() => main.Automation.Save(new AutomationSettings(Scheduled: true, Times: "7 o'clock")));
        Assert.False(main.Automation.Settings.Scheduled);
    }

    [Fact]
    public async Task Pause_stops_runs_and_the_tray_shows_stopped()
    {
        _manager.WithModels().WithProject("demo");
        var (main, context) = await Main();
        var tray = new TrayViewModel(main, new FakeAutostart());

        tray.TogglePause();
        await main.Automation.RunAsync("scheduled");

        Assert.Equal(ManagerState.Stopped, main.Status.State);
        Assert.StartsWith("Automation paused", main.Status.Text, StringComparison.Ordinal);
        Assert.Equal("Resume automation", tray.PauseLabel);
        Assert.Empty(context.Jobs.Jobs);

        tray.TogglePause();
        Assert.Equal(ManagerState.Running, main.Status.State);
    }

    [Fact]
    public async Task Polling_runs_after_the_interval_and_allow_posts_with_a_notification()
    {
        var azure = _manager.WithReview();
        var (main, context) = await Main();
        PostingStore.Save(context.PostingFile, new PostingPolicy().With("Demo Author", PostingRule.Allow));
        main.Automation.Save(new AutomationSettings(Polling: true, PollMinutes: 15, CollectStats: false));
        var start = new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

        main.Automation.Tick(start);
        main.Automation.Tick(start.AddMinutes(10));
        Assert.Empty(context.Jobs.Jobs);
        main.Automation.Tick(start.AddMinutes(15));
        await main.Automation.Running;

        var job = Assert.Single(context.Jobs.Jobs);
        Assert.Equal(("Automatic review (polling)", "done", 1d), (job.Name, job.Status, job.Fraction));
        Assert.Contains(azure.Requests, r => r.Method == HttpMethod.Post && r.Path.EndsWith("/threads", StringComparison.Ordinal));
        Assert.Contains("1 reviewed", main.Automation.LastSummary, StringComparison.Ordinal);
        var (title, text, open) = Assert.Single(_notifier.Shown);
        Assert.Equal(AutomationController.NotificationTitle, title);
        Assert.Contains("new critical or major findings", text, StringComparison.Ordinal);

        open!();
        Assert.IsType<FindingQueueViewModel>(main.Page);
    }

    [Fact]
    public async Task Ask_by_default_posts_nothing_and_the_second_run_skips_unchanged()
    {
        var azure = _manager.WithReview();
        var (main, _) = await Main();

        await main.Automation.RunAsync("by hand");
        await main.Automation.RunAsync("by hand");

        Assert.DoesNotContain(azure.Requests, r => r.Method == HttpMethod.Post);
        Assert.Contains("0 reviewed, 1 unchanged", main.Automation.LastSummary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Settings_page_keeps_posting_per_author()
    {
        _manager.WithModels().WithProject("demo");
        var (main, context) = await Main();
        main.Navigate("settings");
        var settings = Assert.IsType<SettingsViewModel>(main.Page);
        var page = settings.Automation;

        var everyone = Assert.Single(page.Authors);
        Assert.Equal((AutomationSettingsViewModel.EveryoneElse, true), (everyone.Author, everyone.IsAsk));
        page.NewAuthor = "Demo Author";
        page.AddAuthorCommand.Execute(null);
        page.Authors.Single(a => a.Author == "Demo Author").IsAllow = true;
        page.Authors.Single(a => a.IsDefault).IsBlock = true;

        var policy = PostingStore.Load(context.PostingFile);
        Assert.Equal((PostingRule.Allow, PostingRule.Block), (policy.For("Demo Author"), policy.For("Someone")));

        page.Budget = "abc";
        page.SaveCommand.Execute(null);
        Assert.StartsWith("budget:", page.Message, StringComparison.Ordinal);
        page.Budget = "1.20";
        page.Parallel = "20";
        page.SaveCommand.Execute(null);
        Assert.Equal("model calls at the same time: 1 to 16", page.Message);
        page.Parallel = "2";
        page.Scheduled = true;
        page.Times = "07:10";
        page.SaveCommand.Execute(null);
        Assert.Equal("Saved. Scheduled run on weekdays at 07:10.", page.Message);
        Assert.Equal((1.20m, 2), (main.Automation.Settings.Budget, main.Automation.Settings.Parallel));
        main.OpenToDo();
        Assert.Equal(2, main.Session().Workflow.Parallel);

        settings.Notifications.NotifyWaiting = true;
        Assert.True(main.Automation.Settings.NotifyWaiting);
    }

    [Fact]
    public void Notification_text_follows_the_switches()
    {
        var result = new AutomationResult("demo", [], [], Posted: 1, Blocked: 0, Refused: 0, Waiting: 3, NewSevere: 2, CostUsd: 0m);

        Assert.Equal("demo: 2 new critical or major findings · 1 posted", AutomationController.NotificationText(result, new AutomationSettings()));
        Assert.Equal("demo: 2 new critical or major findings · 3 waiting for you · 1 posted",
            AutomationController.NotificationText(result, new AutomationSettings(NotifyWaiting: true)));
        Assert.Null(AutomationController.NotificationText(result with { NewSevere = 0 }, new AutomationSettings()));
    }

    private sealed class FakeTasks : IScheduledTasks
    {
        public IReadOnlyList<TimeOnly> Times { get; private set; } = [];

        public int Removed { get; private set; }

        public void Replace(IReadOnlyList<TimeOnly> times) => Times = times;

        public void Remove()
        {
            Removed++;
            Times = [];
        }
    }

    private sealed class FakeNotifier : INotifier
    {
        public List<(string Title, string Text, Action? Open)> Shown { get; } = [];

        public void Notify(string title, string text, Action? open) => Shown.Add((title, text, open));
    }
}

internal sealed class FakeAutostart : IAutostart
{
    public bool IsEnabled { get; private set; }

    public void SetEnabled(bool enabled) => IsEnabled = enabled;
}
