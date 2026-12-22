using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Core.Models;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>A model to tick for the gym, with its price for the order "cheapest first".</summary>
public sealed class GymModelChoice(string model, string price, decimal? sort, bool selected) : ObservableObject
{
    private bool _isSelected = selected;

    public string Model { get; } = model;

    public string Price { get; } = price;

    public decimal? Sort { get; } = sort;

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }

    /// <summary>Every model of <paramref name="catalog"/>, cheapest first (models without price last), ticked when in
    /// <paramref name="selected"/>.</summary>
    public static IEnumerable<GymModelChoice> Cheapest(ModelCatalog catalog, IReadOnlySet<string> selected)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Models
            .OrderBy(m => m.Price is null).ThenBy(m => m.Price?.InputPerMillion + m.Price?.OutputPerMillion).ThenBy(m => m.Id, StringComparer.Ordinal)
            .Select(m => new GymModelChoice(m.Id,
                m.Price is { } p ? string.Create(CultureInfo.InvariantCulture, $"{p.InputPerMillion:0.00} / {p.OutputPerMillion:0.00}") : "no price",
                m.Price is { } q ? q.InputPerMillion + q.OutputPerMillion : null, selected.Contains(m.Id)));
    }
}

/// <summary>An editable level: id, label, definition and examples (one per line).</summary>
public sealed class LevelRow(LevelSetting level) : ObservableObject
{
    public string Id { get; set; } = level.Id;

    public string Label { get; set; } = level.Label;

    public string Definition { get; set; } = level.Definition;

    public string Examples { get; set; } = level.Examples;
}

/// <summary>An editable severity definition.</summary>
public sealed class SeverityRow(SeveritySetting severity) : ObservableObject
{
    public string Id { get; } = severity.Id;

    public string Definition { get; set; } = severity.Definition;

    public string Examples { get; set; } = severity.Examples;
}

/// <summary>Settings › Project › "Rule repository settings": wiki, release thresholds, statistics, levels and severities of
/// <c>yaar.json</c>, so nothing has to be edited in the file (owner request 19.12.2026). Its models and minimum cases are in
/// Settings › Gym models (decision 71). Saving checks the file with the same reader as every command and commits it.</summary>
public sealed class RepositorySettingsViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private readonly string _root;
    private string _wikiFolder = "wiki";
    private string _wikiPageUrl = "";
    private string _minPullRequests = "10";
    private string _minPrecision = "0.8";
    private string _noisyPrecision = "0.7";
    private bool _statsEnabled = true;
    private string _minReviews = "20";
    private bool _shareDecisions = true;
    private string _lineTolerance = "3";
    private string _teams = "";
    private bool _groupFindings = true;
    private string _groupingModel = "";
    private string? _message;
    private string? _stored;

    public RepositorySettingsViewModel(ManagerContext context, string rulesFolder)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _root = rulesFolder;
        SaveCommand = new AsyncCommand(SaveAsync);
        AddLevelCommand = new RelayCommand(() => Levels.Add(new LevelRow(new LevelSetting("L" + (Levels.Count + 1).ToString(CultureInfo.InvariantCulture), "", "", ""))));
        RemoveLevelCommand = new RelayCommand(l => Levels.Remove((LevelRow)l!), l => l is LevelRow && Levels.Count > 1);
        SaveCommand.Failed += (_, ex) => Message = ex.Message;
        Load();
    }

    public string ConfigPath => RuleConfigFile.PathOf(_root);

    public ObservableCollection<LevelRow> Levels { get; } = [];

    public ObservableCollection<SeverityRow> Severities { get; } = [];

    public string WikiFolder
    {
        get => _wikiFolder;
        set => Set(ref _wikiFolder, value ?? "");
    }

    /// <summary>Address of a rule's wiki page with {id} and {category}; "Update wiki" fills it from Azure DevOps.</summary>
    public string WikiPageUrl
    {
        get => _wikiPageUrl;
        set => Set(ref _wikiPageUrl, value ?? "");
    }

    public string MinPullRequests
    {
        get => _minPullRequests;
        set => Set(ref _minPullRequests, value ?? "");
    }

    public string MinPrecision
    {
        get => _minPrecision;
        set => Set(ref _minPrecision, value ?? "");
    }

    public string NoisyPrecision
    {
        get => _noisyPrecision;
        set => Set(ref _noisyPrecision, value ?? "");
    }

    public bool StatsEnabled
    {
        get => _statsEnabled;
        set => Set(ref _statsEnabled, value);
    }

    public string MinReviews
    {
        get => _minReviews;
        set => Set(ref _minReviews, value ?? "");
    }

    /// <summary>Decisions on findings go to the team through the rule repository (change add-shared-triage).</summary>
    public bool ShareDecisions
    {
        get => _shareDecisions;
        set => Set(ref _shareDecisions, value);
    }

    /// <summary>Teams of the reports, one per line: "Weighing: src/Weighing/, src/Tare/" (change add-report-grouping).</summary>
    public string Teams
    {
        get => _teams;
        set => Set(ref _teams, value ?? "");
    }

    /// <summary>Lines a shared decision may be off from the finding of another review of the same commit.</summary>
    public string LineTolerance
    {
        get => _lineTolerance;
        set => Set(ref _lineTolerance, value ?? "");
    }

    /// <summary>Findings with one cause are one entry, one decision and one comment (change add-finding-groups).</summary>
    public bool GroupFindings
    {
        get => _groupFindings;
        set => Set(ref _groupFindings, value);
    }

    /// <summary>The model asked once per pull request; empty takes the default model.</summary>
    public string GroupingModel
    {
        get => _groupingModel;
        set => Set(ref _groupingModel, value ?? "");
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public AsyncCommand SaveCommand { get; }

    public RelayCommand AddLevelCommand { get; }

    public RelayCommand RemoveLevelCommand { get; }

    /// <summary>Something was typed that is not saved yet.</summary>
    public bool HasChanges => _stored is not null && Snapshot() != _stored;

    /// <summary>Reads <c>yaar.json</c> again (the wiki, the gym or the command line may have changed it); typed values stay.</summary>
    public void Refresh()
    {
        if (!HasChanges && !IsBusy)
        {
            Load();
        }
    }

    /// <summary>The settings typed into the form on top of <paramref name="current"/>, which keeps the models and minimum
    /// cases; throws with what is wrong.</summary>
    public RepositorySettings Collect(RepositorySettings current)
    {
        ArgumentNullException.ThrowIfNull(current);
        return new(
            current.DefaultModel, current.GymModels, current.MinBadCases, current.MinGoodCases,
            WikiFolder, WikiPageUrl.Trim().Length == 0 ? null : WikiPageUrl.Trim(),
            Whole(MinPullRequests, "Pull requests for \"ready for released\""), Share(MinPrecision, "Precision for \"ready for released\""),
            Share(NoisyPrecision, "Precision below which a rule is noisy"),
            StatsEnabled, Whole(MinReviews, "Reviews before statistics marks"),
            [.. Levels.Select(l => new LevelSetting(l.Id, l.Label, l.Definition, l.Examples))],
            [.. Severities.Select(s => new SeveritySetting(s.Id, s.Definition, s.Examples))],
            ShareDecisions, Tolerance(LineTolerance), TeamsChecked(Teams),
            GroupFindings, GroupingModel.Trim().Length == 0 ? null : GroupingModel.Trim());
    }

    /// <summary>The teams text, checked so the form says what is wrong before anything is written.</summary>
    private static string TeamsChecked(string text)
    {
        RuleConfigFile.ParseTeams(text);
        return text;
    }

    /// <summary>A whole number from 0 to 50 lines.</summary>
    private static int Tolerance(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value <= 50
            ? value
            : throw new ArgumentException("Lines a shared decision may be off: a whole number from 0 to 50.");

    private string Snapshot()
    {
        List<string> parts = [WikiFolder, WikiPageUrl, MinPullRequests, MinPrecision, NoisyPrecision, StatsEnabled ? "1" : "0", MinReviews,
            ShareDecisions ? "1" : "0", LineTolerance, Teams, GroupFindings ? "1" : "0", GroupingModel];
        parts.AddRange(Levels.SelectMany(l => new[] { l.Id, l.Label, l.Definition, l.Examples }));
        parts.AddRange(Severities.SelectMany(s => new[] { s.Id, s.Definition, s.Examples }));
        return string.Join('\u001f', parts);
    }

    private void Load() => Loading = LoadLatest("Reading yaar.json …", () => RuleConfigFile.Settings(_root), Apply);

    private void Apply(RepositorySettings settings)
    {
        WikiFolder = settings.WikiFolder;
        WikiPageUrl = settings.WikiPageUrl ?? "";
        MinPullRequests = Text(settings.MinPullRequests);
        MinPrecision = settings.MinPrecision.ToString("0.##", CultureInfo.InvariantCulture);
        NoisyPrecision = settings.NoisyPrecision.ToString("0.##", CultureInfo.InvariantCulture);
        StatsEnabled = settings.StatsEnabled;
        MinReviews = Text(settings.MinReviews);
        ShareDecisions = settings.ShareDecisions;
        LineTolerance = Text(settings.LineTolerance);
        Teams = settings.Teams;
        GroupFindings = settings.GroupFindings;
        GroupingModel = settings.GroupingModel ?? "";
        Levels.Clear();
        foreach (var level in settings.Levels)
        {
            Levels.Add(new LevelRow(level));
        }

        Severities.Clear();
        foreach (var severity in settings.Severities)
        {
            Severities.Add(new SeverityRow(severity));
        }

        _stored = Snapshot();
    }

    private async Task SaveAsync()
    {
        var (root, git) = (_root, _context.Environment.Git);
        RepositorySettings settings;
        try
        {
            // The models and minimum cases come from the file as it is now, not as it was when the form opened.
            settings = Collect(await Task.Run(() => RuleConfigFile.Settings(root)).ConfigureAwait(true));
        }
        catch (ArgumentException ex)
        {
            Message = ex.Message;
            return;
        }

        try
        {
            var commit = await _context.Jobs.Run("Save rule repository settings", (_, _) => RuleConfigFile.Save(root, settings, git));
            Message = commit is null
                ? "Saved in yaar.json (no git folder, or nothing changed)."
                : "Saved in yaar.json and committed (" + commit[..Math.Min(7, commit.Length)] + "). Push it on the Rules page.";
            _stored = Snapshot();
            _context.Log.Info("projects", $"{root}: yaar.json saved");
        }
        catch (InvalidOperationException ex)
        {
            Message = ex.Message;
        }
    }

    internal static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    internal static int Whole(string text, string name) =>
        int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 0
            ? value
            : throw new ArgumentException($"{name}: expected a whole number of 0 or more.");

    private static double Share(string text, string name) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value is >= 0 and <= 1
            ? value
            : throw new ArgumentException($"{name}: expected a number from 0 to 1, for example 0.8.");
}
