using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>Moves between the training pages: the rule detail, the gym, a measurement.</summary>
public interface ITrainNavigator
{
    void OpenRule(string ruleId, bool release = false);

    void OpenRules();

    /// <summary>Opens the gym and measures the rules one after the other.</summary>
    void Measure(IReadOnlyList<string> ruleIds);
}

/// <summary>A row of the rules page: the overview row, its number and its one next-step button.</summary>
public sealed class RuleRowViewModel(RuleRow row, int number, bool modelAccess = true) : ObservableObject
{
    private EffectivenessRow? _readiness;

    public RuleRow Row { get; } = row;

    public int Number { get; } = number;

    /// <summary>"2026-12-17 ✓ model-b", "2026-12-18 ✗ bad 2/5, good 1/1" or "-", as on the command line.</summary>
    public string Measured => Row.Measured is null ? "-"
        : Row.Model is not null ? $"{Row.Measured} ✓ {Row.Model}"
        : $"{Row.Measured} ✗ {Row.Quality ?? "no model"}";

    public string Cases => string.Create(CultureInfo.InvariantCulture, $"{Row.Bad} / {Row.Good}");

    /// <summary>Text of the next-step button; empty when there is none.</summary>
    public string ActionLabel => HasAction ? Label(Row.Action) : "";

    /// <summary>There is a next step; one that needs a model only with model access (decision 87).</summary>
    public bool HasAction => Row.Action != RuleAction.None && (modelAccess || !Row.NeedsModel);

    /// <summary>How ready an observe rule is for released; read after the rows, null until then and for other rules.</summary>
    public EffectivenessRow? Readiness
    {
        get => _readiness;
        set
        {
            if (Set(ref _readiness, value))
            {
                OnPropertyChanged(nameof(IsReady));
                OnPropertyChanged(nameof(ReadinessText));
            }
        }
    }

    /// <summary>"ready for released" is shown below the status (change show-ready-for-released).</summary>
    public bool IsReady => _readiness?.Ready == true;

    public string? ReadinessText => _readiness?.ReadinessText;

    public static string Label(RuleAction action) => action switch
    {
        RuleAction.AddCases => "Add cases in OpenCode",
        RuleAction.Measure => "Measure",
        RuleAction.Improve => "Improve in OpenCode",
        RuleAction.ReleaseObserve or RuleAction.ReleaseReleased => "Release",
        _ => "",
    };
}

/// <summary>"Train › Rules" (requirements "Rules page" and "Rule folder state and actions").</summary>
public sealed class RulesPageViewModel : BusyViewModel
{
    public const string All = "All";
    public static readonly IReadOnlyList<string> Views = ["All", "In review", "Next step open"];

    private readonly ManagerContext _context;
    private readonly Project _project;
    private readonly ITrainNavigator _navigator;
    private readonly Func<ReviewSession?> _session;
    private List<RuleRowViewModel> _all = [];
    private string _view = Views[0];
    private string _category = All;
    private string _status = All;
    private string _level = All;
    private string _state = "";
    private string? _message;
    private int _errors;
    private int _ahead;
    private string _categoriesNote = "";

    public RulesPageViewModel(ManagerContext context, Project project, ITrainNavigator navigator, Func<ReviewSession?> session)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(project);
        _context = context;
        _project = project;
        _navigator = navigator;
        _session = session;
        OpenCommand = new RelayCommand(r => _navigator.OpenRule(((RuleRowViewModel)r!).Row.Id), r => r is RuleRowViewModel);
        ActionCommand = new AsyncCommand(r => ActAsync((RuleRowViewModel)r!), r => r is RuleRowViewModel { HasAction: true });
        SyncCommand = new AsyncCommand(SyncAsync, () => _project.RulesBranch is not null);
        ValidateCommand = new AsyncCommand(ValidateAsync);
        DocsCommand = new AsyncCommand(DocsAsync);
        PublishWikiCommand = new AsyncCommand(PublishWikiAsync);
        MeasureUntestedCommand = new RelayCommand(MeasureUntested, () => ShowsMeasureUntested);
        RefreshCommand = new AsyncCommand(() => RefreshStateAsync(fetch: true));
        RefreshAllCommand = new AsyncCommand(RefreshAllAsync);
        PushCommand = new AsyncCommand(PushAsync, () => _ahead > 0);
        TemplateCommand = new AsyncCommand(TemplateAsync);
        foreach (var command in new[] { SyncCommand, ValidateCommand, DocsCommand, PublishWikiCommand, RefreshCommand, RefreshAllCommand, PushCommand, TemplateCommand })
        {
            command.Failed += (_, ex) => Message = ex.Message;
        }

        Reload();
    }

    /// <summary>Whether a model can be called; what needs one is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    public string ProjectName => _project.Name;

    public ObservableCollection<RuleRowViewModel> Rows { get; } = [];

    public ObservableCollection<string> Categories { get; } = [All];

    public ObservableCollection<string> Statuses { get; } = [All];

    public ObservableCollection<string> Levels { get; } = [All];

    /// <summary>Rules whose next step is "measure", and rules measured with an older prompt.</summary>
    public IReadOnlyList<UntestedRule> Untested { get; private set; } = [];

    public string MeasureUntestedLabel => string.Create(CultureInfo.InvariantCulture, $"Measure {(Untested.Any(u => u.Again) ? "untested and outdated" : "untested")} ({Untested.Count})");

    /// <summary>"Measure untested" is shown only when there is something to measure (owner test 19.12.2026).</summary>
    public bool HasUntested => Untested.Count > 0;

    /// <summary>The button itself also needs model access.</summary>
    public bool ShowsMeasureUntested => HasUntested && _context.Access.IsAvailable;

    /// <summary>"Push" is shown only while local commits are not pushed.</summary>
    public bool CanPush => _ahead > 0;

    /// <summary>"All · 6", "In review · 4", "Next step open · 5".</summary>
    public IReadOnlyList<string> ViewLabels => [.. Views.Select(v => string.Create(CultureInfo.InvariantCulture, $"{v} · {Count(v)}"))];

    /// <summary>"All · 6   In review · 4   Next step open · 5".</summary>
    public string Counts => string.Join("   ", ViewLabels);

    public string View
    {
        get => _view;
        set
        {
            if (Set(ref _view, Views.Contains(value) ? value : Views[0]))
            {
                Filter();
            }
        }
    }

    public string Category
    {
        get => _category;
        set
        {
            if (Set(ref _category, value ?? All))
            {
                Filter();
            }
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            if (Set(ref _status, value ?? All))
            {
                Filter();
            }
        }
    }

    public string Level
    {
        get => _level;
        set
        {
            if (Set(ref _level, value ?? All))
            {
                Filter();
            }
        }
    }

    /// <summary>"rules on main · abc1234 · 2 new commits on the server · 1 local commit not pushed · 0 errors".</summary>
    public string State
    {
        get => _state;
        private set => Set(ref _state, value);
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public RelayCommand OpenCommand { get; }

    public AsyncCommand ActionCommand { get; }

    public AsyncCommand SyncCommand { get; }

    public AsyncCommand ValidateCommand { get; }

    public AsyncCommand DocsCommand { get; }

    /// <summary>"Publish wiki": pages, link template, commit and push (change add-wiki-publish).</summary>
    public AsyncCommand PublishWikiCommand { get; }

    public RelayCommand MeasureUntestedCommand { get; }

    public AsyncCommand RefreshCommand { get; }

    /// <summary>"Refresh": fetch and fast-forward the rule branch when possible, validate, read again – one button for
    /// "Sync rules", "Check server" and "Validate" (owner test 19.12.2026).</summary>
    public AsyncCommand RefreshAllCommand { get; }

    /// <summary>"Push": the rule branch as a fast-forward; only while local commits are not pushed.</summary>
    public AsyncCommand PushCommand { get; }

    /// <summary>"Update template": <c>templates/rule.md</c> in the current rule format and a section per category in
    /// <c>templates/categories.md</c>, after one question; commits and pushes (change add-rule-templates).</summary>
    public AsyncCommand TemplateCommand { get; }

    /// <summary>"Categories without instructions: api, code – …", or empty.</summary>
    public string CategoriesNote
    {
        get => _categoriesNote;
        private set => Set(ref _categoriesNote, value);
    }

    /// <summary>Reads the rules again in the background (after a release, a measurement, a sync).</summary>
    public void Reload() => Loading = ReloadAsync();

    private Task ReloadAsync() => LoadLatest("Reading rules …", () =>
    {
        var overview = Directory.Exists(_project.Rules)
            ? ProjectService.Overview(_project.Rules, activeOnly: false)
            : new RulesOverview([], [$"rule folder not found: {_project.Rules}"], false);
        var untested = overview.Rows.Count > 0 ? SafeUntested() : [];
        return (overview, untested, state: _context.Train.State(_project, fetch: false), without: SafeWithoutInstructions());
    }, loaded =>
    {
        _errors = loaded.overview.Errors.Count;
        _context.Waiting.Take(_project.Name, loaded.overview.Rows);
        _all = [.. loaded.overview.Rows.Select((r, i) => new RuleRowViewModel(r, i + 1, _context.Access.IsAvailable))];
        Untested = loaded.untested;
        var (category, status, level) = (_category, _status, _level);
        _category = Fill(Categories, _all.Select(r => r.Row.Category), category);
        _status = Fill(Statuses, _all.Select(r => r.Row.Status), status);
        _level = Fill(Levels, _all.Select(r => r.Row.Level), level);
        OnPropertyChanged(nameof(Category));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Level));
        Filter();
        RefreshStateText(loaded.state);
        CategoriesNote = loaded.without.Count == 0 ? ""
            : "Categories without instructions for new rules: " + string.Join(", ", loaded.without)
                + " – \"Update template\" adds them to templates/categories.md; fill in what belongs there.";
        OnPropertyChanged(nameof(Untested));
        OnPropertyChanged(nameof(MeasureUntestedLabel));
        OnPropertyChanged(nameof(HasUntested));
        OnPropertyChanged(nameof(ShowsMeasureUntested));
        OnPropertyChanged(nameof(ViewLabels));
        OnPropertyChanged(nameof(Counts));
        MeasureUntestedCommand.Refresh();
        Judging = _session()?.JudgeAsync(_all) ?? Task.CompletedTask;
    });

    /// <summary>Reads how ready the observe rules are, after the rows are shown: it may ask the rule repository for the
    /// decisions of the team.</summary>
    public Task Judging { get; private set; } = Task.CompletedTask;

    /// <summary>Fetches the rule branch and shows new commits on the server.</summary>
    public async Task RefreshStateAsync(bool fetch)
    {
        var project = _project;
        var state = await _context.Jobs.Run("Check rule folder of " + project.Name, (_, _) => _context.Train.State(project, fetch));
        RefreshStateText(state);
    }

    private int Count(string view) => _all.Count(r => Matches(view, r));

    private static bool Matches(string view, RuleRowViewModel row) => view switch
    {
        "In review" => row.Row.InReview,
        "Next step open" => row.HasAction,
        _ => true,
    };

    private void Filter()
    {
        Rows.Clear();
        foreach (var row in _all.Where(Shows))
        {
            Rows.Add(row);
        }
    }

    /// <summary>The row matches the view and the category, status and level filters.</summary>
    private bool Shows(RuleRowViewModel row)
    {
        if (!Matches(_view, row))
        {
            return false;
        }

        var r = row.Row;
        return Is(_category, r.Category) && Is(_status, r.Status) && Is(_level, r.Level);
    }

    private static bool Is(string filter, string value) => filter == All || value == filter;

    /// <summary>Brings the list of a filter up to date in place: an emptied list would take the choice of its drop-down with
    /// it. Returns <paramref name="chosen"/>, or "All" when it is gone.</summary>
    private static string Fill(ObservableCollection<string> target, IEnumerable<string> values, string chosen)
    {
        List<string> wanted = [All, .. values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        InPlace.Update(target, wanted);
        return wanted.Contains(chosen) ? chosen : All;
    }

    private IReadOnlyList<string> SafeWithoutInstructions()
    {
        try
        {
            return Directory.Exists(_project.Rules) ? RuleTemplateService.WithoutInstructions(_project.Rules) : [];
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _context.Log.Warning("rules", "templates not readable", ex);
            return [];
        }
    }

    private async Task TemplateAsync()
    {
        var root = _project.Rules;
        var plan = await InBackground("Checking the templates …", () => RuleTemplateService.Plan(root));
        if (!plan.Changed)
        {
            Message = "Templates are up to date." + (plan.WithoutInstructions.Count > 0 ? " Categories without instructions: " + string.Join(", ", plan.WithoutInstructions) + "." : "");
            return;
        }

        var parts = new List<string>();
        if (plan.RuleChanged)
        {
            parts.Add($"bring {plan.RuleFile} to the current rule format" + (plan.Backup is not null ? $" (your template has no own markers; it is kept as {plan.Backup})" : plan.OwnKept ? " (your own text is kept)" : ""));
        }

        if (plan.CategoriesAdded.Count > 0)
        {
            parts.Add("add sections for " + string.Join(", ", plan.CategoriesAdded) + " to templates/categories.md");
        }
        else if (plan.CategoriesChanged)
        {
            parts.Add("create templates/categories.md");
        }

        if (!_context.Shell.Confirm($"Update the templates of {_project.Name}: {string.Join("; ", parts)}. Then commit the folder templates and push the rule branch?"))
        {
            return;
        }

        var environment = _context.Environment;
        try
        {
            var result = await _context.Jobs.Run("Update template of " + _project.Name, (step, _) =>
            {
                step.Report("writing templates, committing, pushing …");
                return RuleTemplateService.Publish(environment, root);
            }, open: _navigator.OpenRules);
            Message = "Templates updated. " + (result.Committed is null ? "Nothing to commit. " : "Committed. ") + result.Pushed + "."
                + (result.Templates.WithoutInstructions.Count > 0 ? " Fill in the instructions for: " + string.Join(", ", result.Templates.WithoutInstructions) + " (templates/categories.md)." : "");
            _context.Log.Info("templates", $"{_project.Name}: {Message}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            Message = "Templates not updated: " + ex.Message;
        }

        await ReloadAsync();
    }

    private IReadOnlyList<UntestedRule> SafeUntested()
    {
        try
        {
            return Directory.Exists(_project.Rules) ? TrainService.Untested(_project.Rules) : [];
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException)
        {
            _context.Log.Warning("rules", "untested rules not readable", ex);
            return [];
        }
    }

    private void RefreshStateText(RuleFolderState? state)
    {
        _ahead = state?.Ahead ?? 0;
        OnPropertyChanged(nameof(CanPush));
        PushCommand.Refresh();
        var parts = new List<string>();
        if (state is null)
        {
            parts.Add("rule folder " + _project.Rules + " (no git)");
        }
        else
        {
            parts.Add($"rules on {state.Branch ?? "(detached)"} · {state.Head ?? "no commit"}");
            if (state.Behind is > 0 and var behind)
            {
                parts.Add(behind == 1 ? "1 new commit on the server" : string.Create(CultureInfo.InvariantCulture, $"{behind} new commits on the server"));
            }

            if (state.Ahead is > 0 and var ahead)
            {
                parts.Add(ahead == 1 ? "1 local commit not pushed" : string.Create(CultureInfo.InvariantCulture, $"{ahead} local commits not pushed"));
            }

            if (state.Dirty)
            {
                parts.Add("uncommitted changes");
            }

            if (state.FetchProblem is { } problem)
            {
                parts.Add("server not reachable: " + problem);
            }
        }

        parts.Add(_errors == 1 ? "1 error" : string.Create(CultureInfo.InvariantCulture, $"{_errors} errors"));
        State = string.Join(" · ", parts);
    }

    private async Task ActAsync(RuleRowViewModel row)
    {
        switch (row.Row.Action)
        {
            case RuleAction.AddCases:
                Message = await OpenCodeLauncher.OpenAsync(_context, _project, AssistantService.AddCasesPrompt(row.Row.Id, _project.Name)).ConfigureAwait(true);
                break;
            case RuleAction.Improve:
                Message = await OpenCodeLauncher.OpenAsync(_context, _project, AssistantService.ImprovePrompt(row.Row.Id, _project.Name)).ConfigureAwait(true);
                break;
            case RuleAction.Measure:
                _navigator.Measure([row.Row.Id]);
                break;
            case RuleAction.ReleaseObserve:
            case RuleAction.ReleaseReleased:
                _navigator.OpenRule(row.Row.Id, release: true);
                break;
        }
    }

    private async Task SyncAsync()
    {
        var file = _context.ProjectsFile;
        var name = _project.Name;
        var sync = await _context.Jobs.Run("Sync rules of " + name, (_, _) => _context.Projects.Sync(file, name));
        Message = $"Rules {sync.Result} ({sync.Branch}).";
        await ReloadAsync();
    }

    private async Task RefreshAllAsync()
    {
        var notes = new List<string>();
        if (_project.RulesBranch is not null)
        {
            var (file, name) = (_context.ProjectsFile, _project.Name);
            try
            {
                var sync = await _context.Jobs.Run("Refresh rules of " + name, (_, _) => _context.Projects.Sync(file, name), open: _navigator.OpenRules);
                notes.Add($"rules {sync.Result}");
            }
            catch (InvalidOperationException ex)
            {
                notes.Add("not updated: " + ex.Message);
            }
        }

        var root = _project.Rules;
        var check = await InBackground("Validating rules …", () => ProjectService.CheckRules(root));
        notes.Add(check.Errors == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{check.Rules} rules, no errors")
            : string.Create(CultureInfo.InvariantCulture, $"{check.Errors} errors: ") + string.Join(" · ", check.FirstErrors));
        Message = string.Join(" · ", notes) + ".";
        _context.Log.Info("rules", $"{_project.Name}: refresh · {Message}");
        await ReloadAsync();
        if (_project.RulesBranch is null)
        {
            await RefreshStateAsync(fetch: true);
        }
    }

    private async Task PushAsync()
    {
        var pushed = await _context.Jobs.Run("Push rules of " + _project.Name, (_, _) => _context.Train.Push(_project), open: _navigator.OpenRules);
        Message = "Pushed: " + pushed + ".";
        await ReloadAsync();
    }

    private async Task ValidateAsync()
    {
        var root = _project.Rules;
        var check = await InBackground("Validating rules …", () => ProjectService.CheckRules(root));
        Message = check.Errors == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{check.Rules} rules, no errors.")
            : string.Create(CultureInfo.InvariantCulture, $"{check.Errors} errors: ") + string.Join(" · ", check.FirstErrors);
        _context.Log.Info("rules", $"{_project.Name}: validate · {Message}");
        await ReloadAsync();
    }

    private async Task DocsAsync()
    {
        var root = _project.Rules;
        var (examples, wiki) = await _context.Jobs.Run("Generate examples and wiki", (_, _) =>
            (RuleDocsService.WriteExamples(root, null), RuleDocsService.WriteWiki(root)));
        var written = examples.Count(e => e.Outcome == ExamplesOutcome.Written);
        var missing = examples.Where(e => e.Outcome is ExamplesOutcome.MissingBad or ExamplesOutcome.MissingGood or ExamplesOutcome.MissingBoth)
            .Select(e => e.RuleId).ToList();
        Message = string.Create(CultureInfo.InvariantCulture,
            $"Examples written for {written} rules{(missing.Count > 0 ? "; without synthetic cases: " + string.Join(", ", missing) : "")}. Wiki: {wiki.Written.Count} pages written, {wiki.Unchanged} unchanged, {wiki.Removed.Count} removed in {wiki.Folder}. Commit and push them with the rule repository.");
        await ReloadAsync();
    }

    private async Task PublishWikiAsync()
    {
        if (!_context.Shell.Confirm($"Write the examples and wiki pages of {_project.Name}, commit them (rule files with new examples, the wiki folder and the link template in yaar.json) and push the rule branch?"))
        {
            return;
        }

        var (environment, root) = (_context.Environment, _project.Rules);
        try
        {
            var result = await _context.Jobs.Run("Update wiki of " + _project.Name, (step, _) =>
            {
                step.Report("writing examples and pages, committing, pushing …");
                return RuleDocsService.PublishWiki(environment, root, null);
            }, open: _navigator.OpenRules);
            var written = result.Examples.Count(e => e.Outcome == ExamplesOutcome.Written);
            var without = result.WithoutExamples;
            Message = string.Create(CultureInfo.InvariantCulture, $"Examples written for {written} rules. Wiki: {result.Pages.Written.Count} pages written, {result.Pages.Unchanged} unchanged. ")
                + (without.Count > 0 ? "Without examples: " + string.Join(", ", without) + ". " : "")
                + (result.Committed is null ? "Nothing to commit. " : "Committed. ") + result.Pushed + ". "
                + (result.Link switch
                {
                    WikiLink.Found => "Review comments now link the rule pages.",
                    WikiLink.NotPublished => result.Hint,
                    _ => "",
                });
            _context.Log.Info("wiki", $"{_project.Name}: {Message}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            Message = "Wiki not published: " + ex.Message;
        }

        await ReloadAsync();
    }

    private void MeasureUntested() => _navigator.Measure([.. Untested.Select(u => u.RuleId)]);
}
