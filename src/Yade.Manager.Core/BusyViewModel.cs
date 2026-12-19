using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>A page that loads in the background (requirement "Responsive window"): file reads, git and model calls run
/// off the UI thread; while they run the page shows a wait indicator with <see cref="BusyText"/>. Results of a load that
/// was overtaken by a newer one are dropped.</summary>
public abstract class BusyViewModel : ObservableObject
{
    private int _busy;
    private string? _busyText;
    private int _generation;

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
        var result = await InBackground(text, work).ConfigureAwait(true);
        if (generation == Volatile.Read(ref _generation))
        {
            apply(result);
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
