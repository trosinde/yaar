using System.Collections.ObjectModel;
using System.Globalization;
using Yade.Application;
using Yade.Core;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>The gym models: a card on the gym page (decision 69), the step "Gym models" of the setup assistant and the
/// settings section (decision 71). Which models the gym measures each rule with and the default model of rules without their
/// own, keys of <c>yade.json</c>. "Choose models" lists the models of the model sources by itself. The settings add how many
/// synthetic cases a rule needs.</summary>
public sealed class GymModelSettingsViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private readonly Func<Project?> _project;
    private readonly Action? _saved;
    private string? _root;
    private bool _isOpen;
    private string _gymText = "";
    private string _defaultText = "";
    private string _defaultModel = "";
    private string? _message;
    private string _storedChoice = "";
    private string _minBadCases = "1";
    private string _minGoodCases = "1";
    private (string, string) _storedCases = ("1", "1");
    private string? _casesMessage;

    /// <summary>The card for the current project of <paramref name="project"/>.</summary>
    /// <param name="saved">Called after a save, so the page reads its data again; without it the card reads its own.</param>
    public GymModelSettingsViewModel(ManagerContext context, Func<Project?> project, Action? saved = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _project = project;
        _saved = saved;
        OpenCommand = new AsyncCommand(OpenAsync, () => _project() is not null);
        SaveCommand = new AsyncCommand(SaveAsync, () => HasChosen);
        CancelCommand = new RelayCommand(Close);
        SaveCasesCommand = new AsyncCommand(SaveCasesAsync, () => _project() is not null);
        SaveCasesCommand.Failed += (_, ex) => CasesMessage = ex.Message;
        OpenCommand.Failed += (_, ex) => Message = ex.Message;
        SaveCommand.Failed += (_, ex) => Message = ex.Message;
        context.Access.Changed += (_, _) => OnPropertyChanged(nameof(ShowsChoose));
    }

    /// <summary>The models can be listed only with model access (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    /// <summary>Models to tick, cheapest first.</summary>
    public ObservableCollection<GymModelChoice> Choices { get; } = [];

    /// <summary>The same models for the default model.</summary>
    public ObservableCollection<string> Models { get; } = [];

    /// <summary>"Gym models (2): model-a · model-b", or what to do when none is chosen.</summary>
    public string GymText
    {
        get => _gymText;
        private set => Set(ref _gymText, value);
    }

    /// <summary>Number of gym models in <c>yade.json</c>.</summary>
    public int Count { get; private set; }

    /// <summary>"Default model: model-a".</summary>
    public string DefaultText
    {
        get => _defaultText;
        private set => Set(ref _defaultText, value);
    }

    /// <summary>"3 of 31 models chosen – each rule is measured with up to 3 models, cheapest first".</summary>
    public string ChosenText
    {
        get
        {
            var chosen = Choices.Count(c => c.IsSelected);
            return chosen == 0
                ? "No model chosen – tick at least one."
                : string.Create(CultureInfo.InvariantCulture, $"{chosen} of {Choices.Count} models chosen – each rule is measured with up to {chosen}, cheapest first, and its own model. The gym stops at the first one that passes.");
        }
    }

    /// <summary>Model of rules without their own; empty means such a rule is an error.</summary>
    public string DefaultModel
    {
        get => _defaultModel;
        set
        {
            if (Set(ref _defaultModel, value ?? ""))
            {
                OnPropertyChanged(nameof(HasChanges));
            }
        }
    }

    /// <summary>The open choice differs from <c>yade.json</c>.</summary>
    public bool HasChanges => IsOpen && Choice() != _storedChoice;

    /// <summary>At least one model is ticked.</summary>
    public bool HasChosen => Choices.Any(c => c.IsSelected);

    /// <summary>How many synthetic bad and good cases a rule needs before it can be measured; only in the settings.</summary>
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

    public string? CasesMessage
    {
        get => _casesMessage;
        private set => Set(ref _casesMessage, value);
    }

    public bool IsOpen
    {
        get => _isOpen;
        private set
        {
            if (Set(ref _isOpen, value))
            {
                OnPropertyChanged(nameof(ShowsChoose));
            }
        }
    }

    /// <summary>"Choose models" is shown while the choice is closed and there is a model source to list.</summary>
    public bool ShowsChoose => !_isOpen && _context.Access.HasSource;

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    /// <summary>"Choose models": lists the models and opens the choice.</summary>
    public AsyncCommand OpenCommand { get; }

    /// <summary>Writes both keys into <c>yade.json</c> and commits it, like the project settings.</summary>
    public AsyncCommand SaveCommand { get; }

    public RelayCommand CancelCommand { get; }

    /// <summary>Writes the minimum cases into <c>yade.json</c> and commits it.</summary>
    public AsyncCommand SaveCasesCommand { get; }

    /// <summary>The models were saved.</summary>
    public event EventHandler? Saved;

    /// <summary>What <c>yade.json</c> of the current project says; another project closes an open choice.</summary>
    public void Show(string rulesFolder, IReadOnlyList<string> gymModels, string? defaultModel)
    {
        ArgumentNullException.ThrowIfNull(gymModels);
        if (_root is not null && _root != rulesFolder)
        {
            Close();
            Message = null;
        }

        _root = rulesFolder;
        Count = gymModels.Count;
        GymText = gymModels.Count == 0
            ? "Gym models: none chosen yet – the gym measures a rule only with its own model."
            : string.Create(CultureInfo.InvariantCulture, $"Gym models ({gymModels.Count}): ") + string.Join(" · ", gymModels);
        DefaultText = "Default model: " + (defaultModel ?? "none – every rule needs its own");
        OpenCommand.Refresh();
    }

    /// <summary>Reads <c>yade.json</c> of the current project (one small file) and shows it.</summary>
    public void ShowCurrent()
    {
        if (_project() is not { } project || !Directory.Exists(project.Rules))
        {
            Clear();
            return;
        }

        var config = RuleConfigFile.Load(project.Rules);
        var other = _root != project.Rules;
        Show(project.Rules, config.Gym.Models, config.DefaultModel);
        if (other || (_minBadCases, _minGoodCases) == _storedCases)
        {
            MinBadCases = RepositorySettingsViewModel.Text(config.Gym.MinBadCases);
            MinGoodCases = RepositorySettingsViewModel.Text(config.Gym.MinGoodCases);
            _storedCases = (_minBadCases, _minGoodCases);
            CasesMessage = other ? null : CasesMessage;
        }

        SaveCasesCommand.Refresh();
    }

    /// <summary>No project: nothing to choose.</summary>
    public void Clear()
    {
        Close();
        _root = null;
        Count = 0;
        GymText = "";
        DefaultText = "";
        Message = null;
        CasesMessage = null;
        OpenCommand.Refresh();
        SaveCasesCommand.Refresh();
    }

    private void Close()
    {
        IsOpen = false;
        Choices.Clear();
        Models.Clear();
    }

    private async Task OpenAsync()
    {
        var root = _project()!.Rules;
        var file = _context.ModelsFile;
        Message = null;
        var (catalog, settings) = await _context.Jobs.Run("List models", (_, _) =>
            (_context.Models.CatalogIfSetUp(file), RuleConfigFile.Settings(root)));
        if (_project()?.Rules != root)
        {
            return;
        }

        if (catalog is null)
        {
            Message = "No model source set up yet (Settings › Model source).";
            return;
        }

        Close();
        _root = root;
        var choices = GymModelChoice.Cheapest(catalog, settings.GymModels.ToHashSet(StringComparer.Ordinal)).ToList();

        // A saved model the sources do not offer stays visible and ticked: saving must never drop it unseen.
        choices.AddRange(settings.GymModels.Where(m => choices.TrueForAll(c => c.Model != m))
            .Select(m => new GymModelChoice(m, "not offered by your model sources", null, true)).ToList());
        foreach (var choice in choices)
        {
            choice.PropertyChanged += (_, _) => ChoiceChanged();
            Choices.Add(choice);
            Models.Add(choice.Model);
        }

        DefaultModel = settings.DefaultModel ?? "";
        _storedChoice = Choice();
        IsOpen = true;
        ChoiceChanged();
    }

    private string Choice() =>
        string.Join('\n', Choices.Where(c => c.IsSelected).Select(c => c.Model).Order(StringComparer.Ordinal)) + "\n\n" + DefaultModel.Trim();

    private void ChoiceChanged()
    {
        OnPropertyChanged(nameof(ChosenText));
        OnPropertyChanged(nameof(HasChanges));
        SaveCommand.Refresh();
    }

    private async Task SaveAsync()
    {
        var root = _root!;
        var git = _context.Environment.Git;
        var chosen = Choices.Where(c => c.IsSelected).Select(c => c.Model).ToList();
        var model = DefaultModel.Trim();
        var commit = await _context.Jobs.Run("Save gym models", (_, _) =>
            RuleConfigFile.Save(root, RuleConfigFile.Settings(root) with { GymModels = chosen, DefaultModel = model.Length == 0 ? null : model }, git));
        _context.Log.Info("gym", $"gym models: {string.Join(", ", chosen)}; default model: {(model.Length == 0 ? "none" : model)}");
        Close();
        Message = commit is null
            ? "Saved in yade.json."
            : "Saved in yade.json and committed (" + commit[..Math.Min(7, commit.Length)] + "). Push it on the Rules page.";
        if (_saved is null)
        {
            ShowCurrent();
        }
        else
        {
            _saved();
        }

        Saved?.Invoke(this, EventArgs.Empty);
    }

    private async Task SaveCasesAsync()
    {
        var root = _project()!.Rules;
        var git = _context.Environment.Git;
        CasesMessage = null;
        int bad, good;
        try
        {
            bad = RepositorySettingsViewModel.Whole(MinBadCases, "Minimum bad cases");
            good = RepositorySettingsViewModel.Whole(MinGoodCases, "Minimum good cases");
        }
        catch (ArgumentException ex)
        {
            CasesMessage = ex.Message;
            return;
        }

        var commit = await _context.Jobs.Run("Save minimum cases", (_, _) =>
            RuleConfigFile.Save(root, RuleConfigFile.Settings(root) with { MinBadCases = bad, MinGoodCases = good }, git));
        _storedCases = (_minBadCases, _minGoodCases);
        CasesMessage = commit is null
            ? "Saved in yade.json."
            : "Saved in yade.json and committed (" + commit[..Math.Min(7, commit.Length)] + "). Push it on the Rules page.";
    }
}
