using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>A page that loads in the background (requirement "Responsive window"): file reads, git and model calls run
/// off the UI thread; while they run the page shows a wait indicator with <see cref="BusyText"/>. Results of a load that
/// was overtaken by a newer one are dropped.</summary>
public abstract class BusyViewModel : ObservableObject
{
    private int _busy;
    private string? _busyText;
    private int _generation;

    /// <summary>Diagnostic log for the timing lines (source "perf"); set once by the window's view model. Null in
    /// tests that do not care.</summary>
    public static DiagnosticLog? PerfLog { get; set; }

    /// <summary>True while background work of this page runs.</summary>
    public bool IsBusy => _busy > 0;

    /// <summary>"Reading rules …", shown next to the wait indicator.</summary>
    public string? BusyText
    {
        get => _busyText;
        private set => Set(ref _busyText, value);
    }

    /// <summary>The newest load; tests await it.</summary>
    public Task Loading { get; protected set; } = Task.CompletedTask;

    /// <summary>Runs <paramref name="work"/> on the thread pool with the wait indicator.</summary>
    protected async Task<T> InBackground<T>(string text, Func<T> work)
    {
        Enter(text);
        try
        {
            return await Task.Run(work).ConfigureAwait(true);
        }
        finally
        {
            Leave();
        }
    }

    /// <summary>Like <see cref="InBackground{T}"/>, but hands the result to <paramref name="apply"/> only when no newer
    /// load started meanwhile.</summary>
    protected async Task LoadLatest<T>(string text, Func<T> work, Action<T> apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        var generation = Interlocked.Increment(ref _generation);
        var watch = Stopwatch.StartNew();
        var result = await InBackground(text, work).ConfigureAwait(true);
        var read = watch.Elapsed;
        if (generation == Volatile.Read(ref _generation))
        {
            apply(result);
            // One line per load of a page: background read, UI update and how much data (owner request 19.12.2026:
            // navigation is slow with many rules; the log must show times and amounts).
            PerfLog?.Info("perf", string.Create(CultureInfo.InvariantCulture,
                $"{GetType().Name} · {text.TrimEnd(' ', '…')} · read {read.TotalMilliseconds:0} ms · apply {(watch.Elapsed - read).TotalMilliseconds:0} ms · {Amount(result)}"));
        }
        else
        {
            PerfLog?.Info("perf", string.Create(CultureInfo.InvariantCulture,
                $"{GetType().Name} · {text.TrimEnd(' ', '…')} · read {read.TotalMilliseconds:0} ms · dropped (a newer load started)"));
        }
    }

    /// <summary>Like <see cref="LoadLatest{T}"/> for a load that fetches from a repository or asks Azure DevOps for many
    /// pull requests (decision 68): it runs as a job – ring, jobs list with step and Stop, link back to the page through
    /// <paramref name="open"/> – and the page stays usable. <paramref name="failed"/> gets the reason when the job failed or
    /// was stopped; the job registry has logged it.</summary>
    protected async Task LoadAsJob<T>(JobRegistry jobs, string name, Func<JobReporter, CancellationToken, T> work, Action<T> apply, Action<string> failed,
        bool canStop = false, Action? open = null)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(apply);
        ArgumentNullException.ThrowIfNull(failed);
        var generation = Interlocked.Increment(ref _generation);
        var watch = Stopwatch.StartNew();
        T? result = default;
        string? problem = null;
        Enter(name + " … runs as a job; you can open another page meanwhile.");
        try
        {
            result = await jobs.Run(name, work, canStop, open).ConfigureAwait(true);
        }
        catch (OperationCanceledException ex)
        {
            problem = ex.InnerException is TimeoutException timeout ? timeout.Message : "Stopped.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException)
        {
            problem = ex.Message;
        }
        finally
        {
            Leave();
        }

        if (generation != Volatile.Read(ref _generation))
        {
            return;
        }

        if (problem is not null)
        {
            failed(problem);
            return;
        }

        var read = watch.Elapsed;
        apply(result!);
        PerfLog?.Info("perf", string.Create(CultureInfo.InvariantCulture,
            $"{GetType().Name} · {name} · read {read.TotalMilliseconds:0} ms · apply {(watch.Elapsed - read).TotalMilliseconds:0} ms · {Amount(result)}"));
    }

    /// <summary>"rows 412 · untested 5" – counts of the lists in a load result (a list, or a tuple of lists and objects
    /// with a list property such as <c>Rows</c>).</summary>
    public static string Amount(object? result)
    {
        var parts = new List<string>();
        if (result is ITuple tuple)
        {
            for (var i = 0; i < tuple.Length; i++)
            {
                Describe(tuple[i], "item" + (i + 1).ToString(CultureInfo.InvariantCulture), parts);
            }
        }
        else
        {
            Describe(result, "items", parts);
        }

        return parts.Count == 0 ? "no lists" : string.Join(" · ", parts);
    }

    private static void Describe(object? value, string name, List<string> parts)
    {
        switch (value)
        {
            case null or string:
                return;
            case ICollection collection:
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{name} {collection.Count}"));
                return;
        }

        foreach (var property in value.GetType().GetProperties().Where(p => p.GetIndexParameters().Length == 0 && typeof(ICollection).IsAssignableFrom(p.PropertyType)))
        {
            if (property.GetValue(value) is ICollection inner)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{property.Name.ToLowerInvariant()} {inner.Count}"));
            }
        }
    }

    private void Enter(string text)
    {
        Interlocked.Increment(ref _busy);
        BusyText = text;
        OnPropertyChanged(nameof(IsBusy));
    }

    private void Leave()
    {
        if (Interlocked.Decrement(ref _busy) == 0)
        {
            BusyText = null;
        }

        OnPropertyChanged(nameof(IsBusy));
    }
}
