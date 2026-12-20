using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>Automation of the manager as kept in <c>manager.json</c> (change add-manager-automation, design D5).</summary>
/// <param name="Times">Times of the scheduled run on weekdays, for example "07:10, 13:10".</param>
/// <param name="Budget">USD per run; null or 0 for no limit.</param>
public sealed record AutomationSettings(
    bool Scheduled = false, string Times = "07:10, 13:10", bool ReleasedOnly = false, decimal? Budget = 0.50m,
    bool SkipUnchanged = true, bool CollectStats = true, string StatsTime = "18:00",
    bool Polling = false, int PollMinutes = 15, bool Paused = false, bool NotifySevere = true, bool NotifyWaiting = false, int Parallel = 4)
{
    public const int MaxParallel = 16;

    /// <summary>The times of <paramref name="text"/> ("07:10, 13:10"), sorted, without doubles.</summary>
    public static IReadOnlyList<TimeOnly> ParseTimes(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var times = new SortedSet<TimeOnly>();
        foreach (var part in text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TimeOnly.TryParseExact(part, ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                throw new ArgumentException($"'{part}' is not a time like 07:10", nameof(text));
            }

            times.Add(time);
        }

        return [.. times];
    }
}

/// <summary>Tray notifications.</summary>
public interface INotifier
{
    /// <summary>Shows a notification; <paramref name="open"/> runs when it is clicked.</summary>
    void Notify(string title, string text, Action? open);
}

/// <summary>No notifications.</summary>
public sealed class NoNotifier : INotifier
{
    public static readonly NoNotifier Instance = new();

    public void Notify(string title, string text, Action? open)
    {
    }
}

/// <summary>The scheduled run in the Windows task scheduler (design D3).</summary>
public interface IScheduledTasks
{
    /// <summary>Replaces the tasks of the scheduled run by one task per time, Monday to Friday.</summary>
    void Replace(IReadOnlyList<TimeOnly> times);

    /// <summary>Removes all tasks of the scheduled run.</summary>
    void Remove();
}

/// <summary>No task scheduler (tests, systems other than Windows).</summary>
public sealed class NoScheduledTasks : IScheduledTasks
{
    public static readonly NoScheduledTasks Instance = new();

    public void Replace(IReadOnlyList<TimeOnly> times)
    {
    }

    public void Remove()
    {
    }
}

/// <summary>Runs the automation (design D4): all projects one after the other as one stoppable job, polling and the
/// daily statistics from <see cref="Tick"/>, pause, notifications after a run.</summary>
public sealed class AutomationController : ObservableObject
{
    public const string NotificationTitle = "YAAR review";

    private readonly ManagerContext _context;
    private readonly Func<IReadOnlyList<Project>> _projects;
    private readonly Action<string, IReadOnlyList<int>>? _showFindings;
    private DateTimeOffset? _lastRun;
    private DateOnly? _lastStats;
    private bool _running;
    private string? _lastSummary;

    /// <summary>Creates the controller for the automatic and scheduled runs of the given projects.</summary>
    /// <param name="showFindings">Opens the finding queue of a project for some pull requests (click on a notification).</param>
    public AutomationController(ManagerContext context, Func<IReadOnlyList<Project>> projects, Action<string, IReadOnlyList<int>>? showFindings = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _projects = projects;
        _showFindings = showFindings;
    }

    public AutomationSettings Settings => _context.Settings.Automation ?? new();

    public bool Paused => Settings.Paused;

    /// <summary>Called when an automatic run has ended: the window reads again what waits.</summary>
    public Func<Task>? AfterRun { get; set; }

    /// <summary>"demo: 1 reviewed, … · 0.120 USD" of the last run, or null.</summary>
    public string? LastSummary
    {
        get => _lastSummary;
        private set => Set(ref _lastSummary, value);
    }

    /// <summary>The latest run or statistics collection, for tests.</summary>
    public Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>Saves the settings and puts the schedule into the task scheduler.</summary>
    public void Save(AutomationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var times = AutomationSettings.ParseTimes(settings.Times);
        if (settings.PollMinutes < 1)
        {
            throw new ArgumentException("look for new pull requests at least every minute", nameof(settings));
        }

        if (settings.Parallel is < 1 or > AutomationSettings.MaxParallel)
        {
            throw new ArgumentException("model calls at the same time: 1 to 16", nameof(settings));
        }

        if (settings.Scheduled && times.Count == 0)
        {
            throw new ArgumentException("give at least one time for the scheduled run", nameof(settings));
        }

        _context.Settings = _context.Settings with { Automation = settings };
        if (settings.Scheduled)
        {
            _context.ScheduledTasks.Replace(times);
        }
        else
        {
            _context.ScheduledTasks.Remove();
        }

        _context.Log.Info("automation", $"saved: scheduled {settings.Scheduled} ({settings.Times}), polling {settings.Polling} ({settings.PollMinutes} min), budget {settings.Budget?.ToString(CultureInfo.InvariantCulture) ?? "none"} USD, {(settings.ReleasedOnly ? "released only" : "observe + released")}");
        OnPropertyChanged(nameof(Settings));
        OnPropertyChanged(nameof(Paused));
    }

    /// <summary>"Pause automation" and "Resume automation" (requirement "Pause automation").</summary>
    public void SetPaused(bool paused)
    {
        if (paused == Paused)
        {
            return;
        }

        _context.Settings = _context.Settings with { Automation = Settings with { Paused = paused } };
        _context.Log.Info("automation", paused ? "paused" : "resumed");
        OnPropertyChanged(nameof(Settings));
        OnPropertyChanged(nameof(Paused));
    }

    /// <summary>Called every minute by the window's timer: polling when the interval passed, statistics once a day after
    /// their time. The first tick only starts the polling clock.</summary>
    public void Tick(DateTimeOffset now)
    {
        var settings = Settings;
        if (settings.Paused)
        {
            return;
        }

        if (settings.Polling)
        {
            if (_lastRun is null)
            {
                _lastRun = now;
            }
            else if (ReviewSchedule.IsDue(_lastRun, now, TimeSpan.FromMinutes(settings.PollMinutes)))
            {
                Running = RunAsync("polling", now);
                return;
            }
        }

        var today = DateOnly.FromDateTime(now.LocalDateTime);
        if (settings.CollectStats && _lastStats != today && TimeOnly.TryParse(settings.StatsTime, CultureInfo.InvariantCulture, out var at)
            && TimeOnly.FromDateTime(now.LocalDateTime) >= at)
        {
            _lastStats = today;
            Running = CollectStatsAsync();
        }
    }

    /// <summary>Runs the automation over all projects now (scheduled start, polling, "Run automation now"). Does nothing
    /// while paused or while a run is going; both are logged.</summary>
    public async Task RunAsync(string reason, DateTimeOffset? now = null)
    {
        if (Paused)
        {
            _context.Log.Info("automation", reason + ": skipped, automation is paused");
            return;
        }

        if (_running)
        {
            _context.Log.Info("automation", reason + ": skipped, a run is going");
            return;
        }

        // The command line may have changed the source or the key since the window opened.
        _context.Access.Refresh();
        if (!_context.Access.IsAvailable)
        {
            _lastRun = now ?? DateTimeOffset.Now;
            _context.Log.Info("automation", reason + ": skipped, no model access (" + _context.Access.Reason + ")");
            LastSummary = "Skipped: no model access.";
            return;
        }

        _running = true;
        _lastRun = now ?? DateTimeOffset.Now;
        var settings = Settings;
        var projects = _projects();
        var options = new AutomationOptions(settings.ReleasedOnly ? RuleStatus.Released : null, settings.Budget, settings.SkipUnchanged,
            typeof(AutomationController).Assembly.GetName().Version?.ToString() ?? "0.0.0", settings.Parallel);
        var automation = _context.Automation;
        var posting = _context.PostingFile;
        var log = _context.Log;
        try
        {
            var results = await _context.Jobs.Run("Automatic review (" + reason + ")", (step, token) =>
            {
                var list = new List<AutomationResult>();
                foreach (var (project, index) in projects.Select((p, i) => (p, i)))
                {
                    token.ThrowIfCancellationRequested();
                    step.Report(project.Name + " · reading open pull requests …", (double)index / projects.Count);
                    try
                    {
                        var steps = new StepSink(s => step.Report(project.Name + " " + s.Text, (index + s.Fraction) / projects.Count));
                        var result = automation.Run(project, posting, options, steps, token);
                        log.Info("automation", result.Summary);
                        if (result.Usage is { } usage)
                        {
                            if (usage.Problem is null)
                            {
                                log.Info("stats", project.Name + ": " + usage.Text);
                            }
                            else
                            {
                                log.Warning("stats", project.Name + ": " + usage.Text);
                            }
                        }
                        list.Add(result);
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException)
                    {
                        log.Error("automation", project.Name + ": run failed", ex);
                    }
                }

                return list;
            }, canStop: true).ConfigureAwait(true);
            LastSummary = results.Count == 0 ? "No project ran." : string.Join(" · ", results.Select(r => r.Summary));
            Notify(results, settings);
        }
        catch (OperationCanceledException)
        {
            LastSummary = "Stopped.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
        {
            LastSummary = "Failed: " + ex.Message;
        }
        finally
        {
            _running = false;
        }

        if (AfterRun is { } after)
        {
            await after().ConfigureAwait(true);
        }
    }

    /// <summary>Collects the usage statistics of all projects (as <c>yaar stats collect</c>).</summary>
    public async Task CollectStatsAsync()
    {
        var projects = _projects();
        var stats = _context.Stats;
        var log = _context.Log;
        try
        {
            await _context.Jobs.Run("Collect usage statistics", (step, _) =>
            {
                foreach (var project in projects)
                {
                    step.Report(project.Name + " …");
                    var collected = stats.Collect(project.Rules, null);
                    log.Info("stats", $"{project.Name}: {string.Join(" · ", collected.Repositories.Select(r => $"{r.Repository}: {r.Stored} stored{(r.Error is null ? "" : ", " + r.Error)}").Concat(collected.Problems))}");
                }

                return true;
            }).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or HttpRequestException)
        {
            // The job list shows the error; the next day tries again.
        }
    }

    /// <summary>"demo: 2 new critical or major findings · 3 waiting" for one project.</summary>
    public static string? NotificationText(AutomationResult result, AutomationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(settings);
        var parts = new List<string>();
        if (settings.NotifySevere && result.NewSevere > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{result.NewSevere} new critical or major findings"));
        }

        if (settings.NotifyWaiting && result.Waiting > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{result.Waiting} waiting for you"));
        }

        if (parts.Count == 0)
        {
            return null;
        }

        if (result.Posted > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{result.Posted} posted"));
        }

        return result.Project + ": " + string.Join(" · ", parts);
    }

    private void Notify(IReadOnlyList<AutomationResult> results, AutomationSettings settings)
    {
        foreach (var result in results)
        {
            if (NotificationText(result, settings) is not { } text)
            {
                continue;
            }

            var prs = result.Lines.Select(l => l.PullRequest).ToList();
            var project = result.Project;
            _context.Notifier.Notify(NotificationTitle, text, _showFindings is null ? null : () => _showFindings(project, prs));
        }
    }

    private sealed class StepSink(Action<ReviewStep> report) : IProgress<ReviewStep>
    {
        public void Report(ReviewStep value) => report(value);
    }
}
