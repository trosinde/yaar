using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>One long step of the manager (model check, clone, sync, review, measurement, update). The jobs list shows
/// name, start, current step and error; jobs whose work honours the token can be stopped (change add-manager-progress).</summary>
public sealed class Job : ObservableObject, IDisposable
{
    private readonly CancellationTokenSource _cancel = new();
    private string _status = "running";
    private string? _step;
    private bool _isDone;
    private string? _error;

    internal Job(string name, bool canStop, DateTimeOffset started)
    {
        Name = name;
        CanStop = canStop;
        Started = started;
        StopCommand = new RelayCommand(Cancel, () => CanStop && !IsDone);
    }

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

    /// <summary>Number of jobs not done yet.</summary>
    public int Running => Jobs.Count(j => !j.IsDone);

    /// <summary>Number of failed jobs in the list (until "Clear done").</summary>
    public int Failed => Jobs.Count(j => j.IsFailed);

    public event EventHandler? Changed;

    /// <summary>Runs <paramref name="work"/> as a job; progress texts become the job's step. With
    /// <paramref name="canStop"/> the jobs list offers "Stop", which cancels the token handed to the work. The result or
    /// the exception of the work is the result of the task.</summary>
    public async Task<T> Run<T>(string name, Func<IProgress<string>, CancellationToken, T> work, bool canStop = false)
    {
        ArgumentNullException.ThrowIfNull(work);
        var job = new Job(name, canStop, DateTimeOffset.Now);
        dispatcher.Post(() =>
        {
            Jobs.Add(job);
            Changed?.Invoke(this, EventArgs.Empty);
        });
        var progress = new Reporter(text => dispatcher.Post(() => job.Step = text));
        var watch = Stopwatch.StartNew();
        log?.Info("job", name + " started");
        try
        {
            var result = await Task.Run(() => work(progress, job.Token), job.Token);
            dispatcher.Post(() => job.Status = "done");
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
                Changed?.Invoke(this, EventArgs.Empty);
            });
            job.Dispose();
        }
    }

    /// <summary>Removes the jobs that are done from the list.</summary>
    public void ClearDone()
    {
        foreach (var job in Jobs.Where(j => j.IsDone).ToList())
        {
            Jobs.Remove(job);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Reporter(Action<string> report) : IProgress<string>
    {
        public void Report(string value) => report(value);
    }
}
