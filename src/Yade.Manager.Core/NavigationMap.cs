using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>The two areas of the window (requirement "Two areas").</summary>
public enum Area
{
    Work,
    Reporting,
}

/// <summary>One entry of the navigation: key, label as shown, group heading (none for top-level entries), area, and
/// for pages of later phases what they will do and when.</summary>
public sealed record NavEntry(string Key, string Label, string? Group, Area Area, string? Planned = null, string? Phase = null);

/// <summary>The navigation of the UI design ("Komponente · Navigation").</summary>
public static class NavigationMap
{
    public const string ToDo = "todo";
    public const string Rules = "rules";
    public const string Gym = "gym";
    public const string NewRules = "newrules";
    public const string PullRequests = "prs";
    public const string LastRun = "lastrun";
    public const string Settings = "settings";
    public const string QualityReport = "report";
    public const string Effectiveness = "impact";
    public const string Coverage = "coverage";
    public const string Costs = "costs";

    public static IReadOnlyList<NavEntry> Entries { get; } =
    [
        new(ToDo, "To do", null, Area.Work, "Findings to decide and rules waiting for you, each with one next step.", "Review (phase 3)"),
        new(PullRequests, "Open pull requests", "Review", Area.Work, "Open pull requests into the target branch, with their last review.", "Review (phase 3)"),
        new(LastRun, "Last run", "Review", Area.Work, "Pull requests × rules of the last review run; go through all findings.", "Review (phase 3)"),
        new(Rules, "Rules", "Train", Area.Work, "The rules of the project with one next step each.", "Train (phase 2)"),
        new(Gym, "Gym", "Train", Area.Work, "Measurements of rules: boxes per case and model, release from the result.", "Train (phase 2)"),
        new(NewRules, "New rules", "Train", Area.Work, "New rules from the review comments of chosen people.", "Train"),
        new(Settings, "Settings", null, Area.Work),
        new(QualityReport, "Quality report", null, Area.Reporting, "Pull request quality against the released rules over a period.", null),
        new(Effectiveness, "Rule effectiveness", null, Area.Reporting, "Which rules earn their tokens on real pull requests.", null),
        new(Coverage, "Review coverage", null, Area.Reporting, "Human reviews and YADE side by side.", null),
        new(Costs, "Costs", null, Area.Reporting, "Execution and training of the whole team, per month and year, with projections.", null),
    ];

    public static NavEntry Find(string key) =>
        Entries.FirstOrDefault(e => e.Key == key) ?? throw new ArgumentException("unknown page: " + key, nameof(key));

    /// <summary>The first page of an area.</summary>
    public static string Home(Area area) => area == Area.Work ? ToDo : QualityReport;
}

/// <summary>One entry as the navigation shows it.</summary>
public sealed class NavItemViewModel(NavEntry entry) : ObservableObject
{
    private bool _isSelected;

    public NavEntry Entry { get; } = entry;

    public string Label => Entry.Label;

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }
}

/// <summary>A group of entries under an optional heading.</summary>
public sealed record NavGroupViewModel(string? Title, IReadOnlyList<NavItemViewModel> Items)
{
    public bool HasTitle => Title is not null;

    /// <summary>The settings sit apart from the work pages, below a line.</summary>
    public bool IsSettings => Items.Any(i => i.Entry.Key == NavigationMap.Settings);
}

/// <summary>A page of a later phase: what it will do and "Comes with &lt;phase name&gt;". A rule opened from the
/// search is shown here until the rules page exists.</summary>
public sealed class PlannedPageViewModel(NavEntry entry, RuleRow? rule = null, Action? setup = null)
{
    private readonly Action? _setup = setup;

    public string Title => entry.Label;

    /// <summary>No project yet: the page leads into the setup assistant instead of staying empty (owner test 19.12.2026).</summary>
    public bool NoProject => _setup is not null;

    public string Description => NoProject
        ? "No project yet. A project says where the code and the rules come from; the setup assistant asks for everything in a few steps."
        : entry.Planned ?? "";

    public string PhaseText => NoProject ? "" : "Comes with " + (entry.Phase ?? "a later phase");

    public RelayCommand SetupCommand => new(() => _setup?.Invoke(), () => _setup is not null);

    public RuleRow? Rule { get; } = rule;

    public bool HasRule => Rule is not null;
}
