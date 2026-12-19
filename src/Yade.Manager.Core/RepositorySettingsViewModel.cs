using System.Collections.ObjectModel;
using System.Globalization;
using Yade.Application;
using Yade.Core.Models;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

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

/// <summary>Setup assistant, after the first project: the gym models of its <c>yade.json</c> to tick, cheapest first,
/// written like <c>yade setup</c> step 5 (not committed; polish-manager-first-use 3.5).</summary>
public sealed class GymModelPickerViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private readonly string _root;
    private string? _message;

    public GymModelPickerViewModel(ManagerContext context, string rulesFolder)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _root = rulesFolder;
        LoadCommand = new AsyncCommand(LoadAsync);
        SaveCommand = new RelayCommand(Save, () => Choices.Any(c => c.IsSelected));
        LoadCommand.Failed += (_, ex) => Message = ex.Message;
    }

    /// <summary>Models to tick, cheapest first; empty until "List models".</summary>
    public ObservableCollection<GymModelChoice> Choices { get; } = [];

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public AsyncCommand LoadCommand { get; }

    public RelayCommand SaveCommand { get; }

    private async Task LoadAsync()
    {
        var (file, root) = (_context.ModelsFile, _root);
        var (catalog, current) = await _context.Jobs.Run("List models", (_, _) =>
            (_context.Models.CatalogIfSetUp(file), RuleConfigFile.Settings(root).GymModels));
        Choices.Clear();
        if (catalog is null)
        {
            Message = "No model source set up yet.";
            return;
        }

        foreach (var choice in GymModelChoice.Cheapest(catalog, current.ToHashSet(StringComparer.Ordinal)))
        {
            choice.PropertyChanged += (_, _) => SaveCommand.Refresh();
            Choices.Add(choice);
        }

        SaveCommand.Refresh();
        Message = string.Create(CultureInfo.InvariantCulture, $"{catalog.Models.Count} models, cheapest first (USD per million tokens). Tick two or three of different price.");
    }

    private void Save()
    {
        var chosen = Choices.Where(c => c.IsSelected).Select(c => c.Model).ToList();
        RuleConfigFile.WriteGymModels(_root, chosen);
        _context.Log.Info("setup", "gym models: " + string.Join(", ", chosen));
        Message = "Gym models saved in yade.json: " + string.Join(", ", chosen) + ". Commit and push it on the Rules page.";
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

/// <summary>Settings › Projects › Edit › "Rule repository settings": every key of <c>yade.json</c> – default model,
/// gym models, minimum cases, wiki, release thresholds, statistics, levels and severities – so nothing has to be edited
/// in the file (owner request 19.12.2026). Saving checks the file with the same reader as every command and commits it.</summary>
public sealed class RepositorySettingsViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private readonly string _root;
    private string _defaultModel = "";
    private string _minBadCases = "1";
    private string _minGoodCases = "1";
    private string _wikiFolder = "wiki";
    private string _wikiPageUrl = "";
    private string _minPullRequests = "10";
    private string _minPrecision = "0.8";
    private string _noisyPrecision = "0.7";
    private bool _statsEnabled = true;
    private string _minReviews = "20";
    private string? _message;
    private IReadOnlyList<string> _gymModels = [];

    public RepositorySettingsViewModel(ManagerContext context, string rulesFolder)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _root = rulesFolder;
        LoadModelsCommand = new AsyncCommand(LoadModelsAsync);
        SaveCommand = new AsyncCommand(SaveAsync);
        AddLevelCommand = new RelayCommand(() => Levels.Add(new LevelRow(new LevelSetting("L" + (Levels.Count + 1).ToString(CultureInfo.InvariantCulture), "", "", ""))));
        RemoveLevelCommand = new RelayCommand(l => Levels.Remove((LevelRow)l!), l => l is LevelRow && Levels.Count > 1);
        foreach (var command in new[] { LoadModelsCommand, SaveCommand })
        {
            command.Failed += (_, ex) => Message = ex.Message;
        }

        Loading = LoadLatest("Reading yade.json …", () => RuleConfigFile.Settings(_root), Apply);
    }

    public string ConfigPath => RuleConfigFile.PathOf(_root);

    /// <summary>Models of the model sources for the default model; filled by "List models".</summary>
    public ObservableCollection<string> Models { get; } = [];

    /// <summary>Gym models to tick, cheapest first.</summary>
    public ObservableCollection<GymModelChoice> GymModels { get; } = [];

    public ObservableCollection<LevelRow> Levels { get; } = [];

    public ObservableCollection<SeverityRow> Severities { get; } = [];

    public string DefaultModel
    {
        get => _defaultModel;
        set => Set(ref _defaultModel, value ?? "");
    }

    public string MinBadCases
    {
        get => _minBadCases;
        set => Set(ref _minBadCases, value ?? "");
    }

    public string MinGoodCases
    {
        get => _minGoodCases;
        set => Set(ref _minGoodCases, value ?? "");
    }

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

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public AsyncCommand LoadModelsCommand { get; }

    public AsyncCommand SaveCommand { get; }

    public RelayCommand AddLevelCommand { get; }

    public RelayCommand RemoveLevelCommand { get; }

    /// <summary>The settings typed into the form; throws with what is wrong.</summary>
    public RepositorySettings Collect() => new(
        DefaultModel.Trim().Length == 0 ? null : DefaultModel.Trim(),
        GymModels.Count > 0 ? [.. GymModels.Where(m => m.IsSelected).Select(m => m.Model)] : _gymModels,
        Whole(MinBadCases, "Minimum bad cases"), Whole(MinGoodCases, "Minimum good cases"),
        WikiFolder, WikiPageUrl.Trim().Length == 0 ? null : WikiPageUrl.Trim(),
        Whole(MinPullRequests, "Pull requests for \"ready for released\""), Share(MinPrecision, "Precision for \"ready for released\""),
        Share(NoisyPrecision, "Precision below which a rule is noisy"),
        StatsEnabled, Whole(MinReviews, "Reviews before statistics marks"),
        [.. Levels.Select(l => new LevelSetting(l.Id, l.Label, l.Definition, l.Examples))],
        [.. Severities.Select(s => new SeveritySetting(s.Id, s.Definition, s.Examples))]);

    private void Apply(RepositorySettings settings)
    {
        DefaultModel = settings.DefaultModel ?? "";
        _gymModels = settings.GymModels;
        MinBadCases = Text(settings.MinBadCases);
        MinGoodCases = Text(settings.MinGoodCases);
        WikiFolder = settings.WikiFolder;
        WikiPageUrl = settings.WikiPageUrl ?? "";
        MinPullRequests = Text(settings.MinPullRequests);
        MinPrecision = settings.MinPrecision.ToString("0.##", CultureInfo.InvariantCulture);
        NoisyPrecision = settings.NoisyPrecision.ToString("0.##", CultureInfo.InvariantCulture);
        StatsEnabled = settings.StatsEnabled;
        MinReviews = Text(settings.MinReviews);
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

        GymModels.Clear();
        foreach (var model in _gymModels)
        {
            GymModels.Add(new GymModelChoice(model, "", null, true));
        }

        Message = "Gym models: " + (_gymModels.Count == 0 ? "none" : string.Join(", ", _gymModels)) + ". \"List models\" shows all models to choose from.";
    }

    private async Task LoadModelsAsync()
    {
        var file = _context.ModelsFile;
        var catalog = await _context.Jobs.Run("List models", (_, _) => _context.Models.CatalogIfSetUp(file));
        if (catalog is null)
        {
            Message = "No model source set up (Settings › Model sources and key).";
            return;
        }

        var selected = GymModels.Where(m => m.IsSelected).Select(m => m.Model).ToHashSet(StringComparer.Ordinal);
        Models.Clear();
        GymModels.Clear();
        foreach (var choice in GymModelChoice.Cheapest(catalog, selected))
        {
            Models.Add(choice.Model);
            GymModels.Add(choice);
        }

        Message = string.Create(CultureInfo.InvariantCulture, $"{catalog.Models.Count} models, cheapest first (USD per million tokens). Tick two or three of different price for the gym.");
    }

    private async Task SaveAsync()
    {
        RepositorySettings settings;
        try
        {
            settings = Collect();
        }
        catch (ArgumentException ex)
        {
            Message = ex.Message;
            return;
        }

        var (root, git) = (_root, _context.Environment.Git);
        try
        {
            var commit = await _context.Jobs.Run("Save rule repository settings", (_, _) => RuleConfigFile.Save(root, settings, git));
            Message = commit is null
                ? "Saved in yade.json (no git folder, or nothing changed)."
                : "Saved in yade.json and committed (" + commit[..Math.Min(7, commit.Length)] + "). Push it on the Rules page.";
            _context.Log.Info("projects", $"{root}: yade.json saved");
        }
        catch (InvalidOperationException ex)
        {
            Message = ex.Message;
        }
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static int Whole(string text, string name) =>
        int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 0
            ? value
            : throw new ArgumentException($"{name}: expected a whole number of 0 or more.");

    private static double Share(string text, string name) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value is >= 0 and <= 1
            ? value
            : throw new ArgumentException($"{name}: expected a number from 0 to 1, for example 0.8.");
}
