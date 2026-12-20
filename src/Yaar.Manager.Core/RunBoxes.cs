using System.Globalization;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>What became of one run of a test case (requirement "States of a gym run").</summary>
public enum RunState
{
    /// <summary>Not started yet; the measurement goes on.</summary>
    Waiting,

    /// <summary>Did what it should: bad case found, good case clean.</summary>
    Hit,

    /// <summary>Ran, but did not do what it should.</summary>
    Miss,

    /// <summary>Started, but the model could not be reached; counts neither way.</summary>
    NotReached,

    /// <summary>Never started, and never will in this measurement.</summary>
    Skipped,
}

/// <summary>One box: a run of a case, or an entry of the legend with its <see cref="Meaning"/>.</summary>
public sealed class RunBox : ObservableObject
{
    private RunState _state;

    public RunState State
    {
        get => _state;
        internal set => Set(ref _state, value);
    }

    public string Meaning => _state switch
    {
        RunState.Hit => "did what it should",
        RunState.Miss => "ran, but did not",
        RunState.Skipped => "skipped, never ran",
        RunState.NotReached => "model not reached, counts neither way",
        _ => "still waiting",
    };

    /// <summary>All states with their meaning, in the order of the legend.</summary>
    public static IReadOnlyList<RunBox> Legend { get; } =
        [.. new[] { RunState.Hit, RunState.Miss, RunState.Skipped, RunState.NotReached, RunState.Waiting }.Select(s => new RunBox { _state = s })];
}

/// <summary>The runs of one case with one model: a box per run and the result in words.</summary>
public sealed class CaseCell(string caseName, int runs) : ObservableObject
{
    private string? _skipReason;

    public string Case { get; } = caseName;

    public IReadOnlyList<RunBox> Runs { get; } = [.. Enumerable.Range(0, runs).Select(_ => new RunBox())];

    /// <summary>"0 of 5", "3 of 4 · 1 not reached", "skipped, gate 1 failed"; empty while nothing has run. Runs that did
    /// not reach the model are not counted, as in the percentage.</summary>
    public string Summary
    {
        get
        {
            var hits = Count(RunState.Hit);
            var asked = hits + Count(RunState.Miss);
            var lost = Count(RunState.NotReached);
            if (asked + lost == 0)
            {
                return Count(RunState.Skipped) == 0 ? "" : _skipReason is null ? "skipped" : "skipped, " + _skipReason;
            }

            return string.Create(CultureInfo.InvariantCulture, $"{hits} of {asked}{(lost > 0 ? $" · {lost} not reached" : "")}");
        }
    }

    internal bool IsOpen => Runs.Any(r => r.State == RunState.Waiting);

    internal void Set(int run, RunState state)
    {
        if (run >= 1 && run <= Runs.Count)
        {
            Runs[run - 1].State = state;
            OnPropertyChanged(nameof(Summary));
        }
    }

    /// <summary>Runs still waiting will not come any more.</summary>
    internal void Skip(string? reason)
    {
        _skipReason = reason;
        foreach (var run in Runs.Where(r => r.State == RunState.Waiting))
        {
            run.State = RunState.Skipped;
        }

        OnPropertyChanged(nameof(Summary));
    }

    private int Count(RunState state) => Runs.Count(r => r.State == state);
}
