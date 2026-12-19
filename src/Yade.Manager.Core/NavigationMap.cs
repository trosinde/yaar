using Yade.Application;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>The areas of the window, chosen in the activity bar; the gear opens the settings (decision 70).</summary>
public enum Area
{
    Work,
    Reporting,
    Settings,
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
    public const string Setup = "setup";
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
        new(QualityReport, "Quality report", null, Area.Reporting, "Pull request quality against the released rules over a period.", null),
        new(Effectiveness, "Rule effectiveness", null, Area.Reporting, "Which rules earn their tokens on real pull requests.", null),
        new(Coverage, "Review coverage", null, Area.Reporting, "Human reviews and YADE side by side.", null),
        new(Costs, "Costs", null, Area.Reporting, "Execution and training of the whole team, per month and year, with projections.", null),
        // The assistant first; below it its steps as sections of the same name and order, then what it does not ask for
        // (decision 71).
        new(Setup, "Setup assistant", null, Area.Settings),
        .. SettingsViewModel.StepSections.Select(s => new NavEntry(Section(s), s, "Setup", Area.Settings)),
        new(Section("Automation and posting"), "Automation and posting", "Automation", Area.Settings),
        new(Section("Notifications"), "Notifications", "Automation", Area.Settings),
        new(Section("Repository cache"), "Repository cache", "This computer", Area.Settings),
        new(Section("About and updates"), "About and updates", "This computer", Area.Settings),
    ];

    /// <summary>The key of a settings section; the first one is "settings".</summary>
    public static string Section(string section) => section == SettingsViewModel.Sections[0] ? Settings : Settings + ":" + section;

    public static NavEntry Find(string key) =>
        Entries.FirstOrDefault(e => e.Key == key) ?? throw new ArgumentException("unknown page: " + key, nameof(key));

    /// <summary>The first page of an area.</summary>
    public static string Home(Area area) => area switch
    {
        Area.Work => ToDo,
        Area.Reporting => QualityReport,
        _ => Settings,
    };
}

/// <summary>One entry as the navigation shows it.</summary>
public sealed class NavItemViewModel(NavEntry entry) : ObservableObject
{
    private bool _isSelected;
    private SetupStepViewModel? _step;

    public NavEntry Entry { get; } = entry;

    public string Label => Entry.Label;

    /// <summary>The setup step of a settings section with its mark (✓ or !), or null.</summary>
    public SetupStepViewModel? Step
    {
        get => _step;
        internal set => Set(ref _step, value);
    }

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
