using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>One long step of the manager (model check, clone, sync, prune); later phases add review runs and gym
/// measurements (design D6).</summary>
public sealed class Job : ObservableObject, IDisposable
{
    private readonly CancellationTokenSource _cancel = new();
    private string _status = "running";
    private bool _isDone;
    private string? _error;

    internal Job(string name) => Name = name;

    public string Name { get; }

    public string Status
    {
        get => _status;
        internal set => Set(ref _status, value);
    }

    public bool IsDone
    {
        get => _isDone;
        internal set => Set(ref _isDone, value);
    }

    public string? Error
    {
        get => _error;
        internal set => Set(ref _error, value);
    }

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

    public event EventHandler? Changed;

    /// <summary>Runs <paramref name="work"/> as a job; progress texts become the job's status. The result or the
    /// exception of the work is the result of the task.</summary>
    public async Task<T> Run<T>(string name, Func<IProgress<string>, CancellationToken, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        var job = new Job(name);
        dispatcher.Post(() =>
        {
            Jobs.Add(job);
            Changed?.Invoke(this, EventArgs.Empty);
        });
        var progress = new Reporter(text => dispatcher.Post(() => job.Status = text));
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
                string.Create(CultureInfo.InvariantCulture, $"{name} {(ex is OperationCanceledException ? "cancelled" : "failed")} after {watch.Elapsed.TotalSeconds:0.0} s"), ex);
            dispatcher.Post(() =>
            {
                job.Status = ex is OperationCanceledException ? "cancelled" : "failed";
                job.Error = ex.Message;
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
