using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>One long step of the manager (model check, clone, sync, review, measurement, update). The jobs list shows
/// name, start, current step and error; jobs whose work honours the token can be stopped (change add-manager-progress).</summary>
public sealed class Job : ObservableObject, IDisposable
{
    private readonly CancellationTokenSource _cancel = new();
    private string _status = "running";
    private string? _step;
    private double? _fraction;
    private bool _isDone;
    private string? _error;

    internal Job(string name, bool canStop, DateTimeOffset started, Action? open = null)
    {
        Name = name;
        CanStop = canStop;
        Started = started;
        StopCommand = new RelayCommand(Cancel, () => CanStop && !IsDone);
        OpenCommand = new RelayCommand(() => open?.Invoke(), () => open is not null);
        CanOpen = open is not null;
    }

    /// <summary>True when the job has a page to go back to (run review, gym, rules); its name is then a link.</summary>
    public bool CanOpen { get; }

    /// <summary>Opens the page of the job (owner test 19.12.2026).</summary>
    public RelayCommand OpenCommand { get; }

    public string Name { get; }

    public DateTimeOffset Started { get; }

    /// <summary>"10:42:05".</summary>
    public string StartedText => Started.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>True when the work stops on <see cref="Cancel"/>.</summary>
    public bool CanStop { get; }

    /// <summary>"running", "done", "failed" or "stopped".</summary>
    public string Status
    {
        get => _status;
        internal set
        {
            if (Set(ref _status, value))
            {
                OnPropertyChanged(nameof(IsFailed));
            }
        }
    }

    /// <summary>The current step, for example "#12 · 3 of 9 rules"; the last one stays after the end.</summary>
    public string? Step
    {
        get => _step;
        internal set => Set(ref _step, value);
    }

    /// <summary>Part done, 0 to 1, or null when the job does not know it (change add-manager-progress-ring, D1).</summary>
    public double? Fraction
    {
        get => _fraction;
        internal set
        {
            if (Set(ref _fraction, value))
            {
                OnPropertyChanged(nameof(HasFraction));
                OnPropertyChanged(nameof(Value));
                OnPropertyChanged(nameof(Percent));
            }
        }
    }

    public bool HasFraction => _fraction is not null;

    /// <summary>The fraction for a progress bar (0 without one).</summary>
    public double Value => _fraction ?? 0;

    /// <summary>"45 %", or empty.</summary>
    public string Percent => _fraction is { } f ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(f * 100)} %") : "";

    public bool IsDone
    {
        get => _isDone;
        internal set
        {
            if (Set(ref _isDone, value))
            {
                StopCommand.Refresh();
            }
        }
    }

    public bool IsFailed => _status == "failed";

    public string? Error
    {
        get => _error;
        internal set => Set(ref _error, value);
    }

    public RelayCommand StopCommand { get; }

    internal CancellationToken Token => _cancel.Token;

    public void Cancel()
    {
        try
        {
            _cancel.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The job ended meanwhile; nothing to cancel.
        }
    }

    public void Dispose() => _cancel.Dispose();
}

/// <summary>Starts jobs on the thread pool and reports their progress on the UI thread. The job button lists them; the
/// updater asks <see cref="Running"/> before it installs. Start, duration, result and every failure go to the
/// diagnostic log.</summary>
public sealed class JobRegistry(IUiDispatcher dispatcher, DiagnosticLog? log = null)
{
    public ObservableCollection<Job> Jobs { get; } = [];

    /// <summary>The jobs as the list shows them: running first, then the ones done, newest first in each part. Running
    /// jobs stay visible however many jobs are done (owner test 19.12.2026).</summary>
    public ObservableCollection<Job> Display { get; } = [];

    /// <summary>Raised when a job's page was opened from the list; the window closes the list.</summary>
    public event EventHandler? Opened;

    /// <summary>Number of jobs not done yet.</summary>
    public int Running => Jobs.Count(j => !j.IsDone);

    /// <summary>Number of failed jobs in the list (until "Clear done").</summary>
    public int Failed => Jobs.Count(j => j.IsFailed);

    /// <summary>Mean part done of the running jobs when all of them know it, else null (one indicator for related
    /// tasks, change add-manager-progress-ring D1).</summary>
    public double? Fraction
    {
        get
        {
            var running = Jobs.Where(j => !j.IsDone).ToList();
            return running.Count > 0 && running.All(j => j.Fraction is not null) ? running.Average(j => j.Fraction!.Value) : null;
        }
    }

    /// <summary>Raised on the UI thread when the step or the part done of a job changed.</summary>
    public event EventHandler? ProgressChanged;

    public event EventHandler? Changed;

    /// <summary>Runs <paramref name="work"/> as a job; progress texts become the job's step. With
    /// <paramref name="canStop"/> the jobs list offers "Stop", which cancels the token handed to the work. The result or
    /// the exception of the work is the result of the task.</summary>
    public async Task<T> Run<T>(string name, Func<JobReporter, CancellationToken, T> work, bool canStop = false, Action? open = null)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var job = new Job(name, canStop, DateTimeOffset.Now, open is null ? null : () =>
        {
            open();
            Opened?.Invoke(this, EventArgs.Empty);
        });
        dispatcher.Post(() =>
        {
            Jobs.Add(job);
            Order();
            Changed?.Invoke(this, EventArgs.Empty);
        });
        var progress = new JobReporter((text, fraction) => dispatcher.Post(() =>
        {
            job.Step = text;
            if (fraction is { } f)
            {
                job.Fraction = Math.Clamp(f, 0, 1);
            }

            ProgressChanged?.Invoke(this, EventArgs.Empty);
        }));
        var watch = Stopwatch.StartNew();
        log?.Info("job", name + " started");
        try
        {
            var result = await Task.Run(() => work(progress, job.Token), job.Token);
            dispatcher.Post(() =>
            {
                job.Status = "done";
                if (job.Fraction is not null)
                {
                    job.Fraction = 1;
                }
            });
            log?.Info("job", string.Create(CultureInfo.InvariantCulture, $"{name} done in {watch.Elapsed.TotalSeconds:0.0} s"));
            return result;
        }
        catch (Exception ex)
        {
            log?.Write(ex is OperationCanceledException ? LogLevel.Warning : LogLevel.Error, "job",
                string.Create(CultureInfo.InvariantCulture, $"{name} {(ex is OperationCanceledException ? "stopped" : "failed")} after {watch.Elapsed.TotalSeconds:0.0} s"), ex);
            dispatcher.Post(() =>
            {
                job.Status = ex is OperationCanceledException ? "stopped" : "failed";
                job.Error = ex is OperationCanceledException ? null : ex.Message;
            });
            throw;
        }
        finally
        {
            dispatcher.Post(() =>
            {
                job.IsDone = true;
                Order();
                Changed?.Invoke(this, EventArgs.Empty);
            });
        }
    }

    /// <summary>Removes the jobs that are done from the list.</summary>
    public void ClearDone()
    {
        foreach (var job in Jobs.Where(j => j.IsDone).ToList())
        {
            Jobs.Remove(job);
        }

        Order();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Fills <see cref="Display"/>: running jobs first, newest first.</summary>
    private void Order()
    {
        Display.Clear();
        foreach (var job in Jobs.OrderBy(j => j.IsDone).ThenByDescending(j => j.Started).ThenByDescending(Jobs.IndexOf))
        {
            Display.Add(job);
        }
    }


}

/// <summary>What the work of a job reports: the step, and the part done when it is known (design D1 of
/// add-manager-progress-ring). <see cref="Report(string)"/> keeps the part done.</summary>
public sealed class JobReporter : IProgress<string>
{
    private readonly Action<string, double?> _report;

    internal JobReporter(Action<string, double?> report) => _report = report;

    public void Report(string value) => _report(value, null);

    public void Report(string step, double fraction) => _report(step, fraction);
}
