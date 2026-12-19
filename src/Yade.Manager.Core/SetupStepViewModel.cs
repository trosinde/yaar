using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>State of a setup step: nothing known yet (no mark), done (✓) or something missing (!).</summary>
public enum StepState
{
    Unknown,
    Done,
    Missing,
}

/// <summary>One step of the setup assistant and the settings section of the same name (decision 71): its state with a
/// short reason, shown in the assistant, in the section and in the side bar.</summary>
/// <param name="title">Name of the step and of the settings section.</param>
/// <param name="details">What the settings section shows in addition, for the link of the assistant.</param>
/// <param name="required">The steps after it need it.</param>
public sealed class SetupStepViewModel(string title, string details, bool required = false) : ObservableObject
{
    private StepState _state;
    private string _text = "";
    private bool _isCurrent;

    public string Title { get; } = title;

    public string Details { get; } = details;

    public bool Required { get; } = required;

    public StepState State
    {
        get => _state;
        private set => Set(ref _state, value);
    }

    /// <summary>"GitHub Copilot", "No API key yet" …</summary>
    public string Text
    {
        get => _text;
        private set => Set(ref _text, value);
    }

    /// <summary>The step the assistant shows.</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        internal set => Set(ref _isCurrent, value);
    }

    internal void Show(StepState state, string text)
    {
        State = state;
        Text = text;
    }
}
