using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>A person found by the scan (or chosen before) with a tick; ticking saves the list at once.</summary>
public sealed class ReviewerRow(DiscoveryReviewer reviewer, bool chosen, bool found, Action changed) : ObservableObject
{
    private bool _isChosen = chosen;

    public DiscoveryReviewer Reviewer { get; } = reviewer;

    public string Name => Reviewer.Name;

    /// <summary>"not found in this period" for a chosen person without a review thread in the period.</summary>
    public string? Note => found ? null : "not found in this period";

    public bool IsChosen
    {
        get => _isChosen;
        set
        {
            if (Set(ref _isChosen, value))
            {
                changed();
            }
        }
    }
}

/// <summary>A rule candidate of the analysis with a tick (change add-comment-analysis). It names nobody.</summary>
public sealed class CandidateRow(CommentCandidate candidate, bool chosen, Action changed) : ObservableObject
{
    private bool _isChosen = chosen;

    public CommentCandidate Candidate { get; } = candidate;

    public string Key => Candidate.Key;

    public string Title => Candidate.Title;

    public string Problem => Candidate.Problem;

    /// <summary>"3 in 2 PRs".</summary>
    public string Comments => string.Create(CultureInfo.InvariantCulture, $"{Candidate.Comments.Count} in {Candidate.PullRequests} PRs");

    public int Fixed => Candidate.Fixed;

    public string Level => Candidate.Level;

    public string Category => Candidate.Category;

    /// <summary>The rule that already checks it, or "–".</summary>
    public string CoveredBy => Candidate.CoveredBy ?? "–";

    public bool IsChosen
    {
        get => _isChosen;
        set
        {
            if (Set(ref _isChosen, value))
            {
                changed();
            }
        }
    }
}

/// <summary>Train › New rules, tab "Review comments" (change add-rule-discovery, decision 66): the scan of who wrote review
/// comments in a period runs by itself on opening; ticks are saved in <c>yaar.json</c> at once; "Find candidates in
/// OpenCode" collects the chosen people's comments locally and opens the skill <c>yaar-rule-discovery</c>. "Find candidates"
/// does the same without OpenCode through YAAR's own model access (change add-comment-analysis, decision 118): collect,
/// estimate, "Start", candidates table, "Create N drafts and measure", "Add N as cases", "Skip". No counts per person
/// anywhere.</summary>
public sealed class NewRulesPageViewModel : BusyViewModel
{
    public const int ThreeMonths = 3;
    public const int SixMonths = 6;
    public const int TwelveMonths = 12;

    /// <summary>Period chips in months.</summary>
    public static readonly IReadOnlyList<int> Periods = [ThreeMonths, SixMonths, TwelveMonths];

    private readonly ManagerContext _context;
    private readonly Project _project;
    private readonly Func<DateTimeOffset> _now;
    private readonly Action? _open;
    private readonly ITrainNavigator? _navigator;
    private List<ReviewerRow> _all = [];
    private AnalysisEstimate? _pending;
    private string? _analysisText;
    private int _months = DiscoveryService.DefaultMonths;
    private string _filter = "";
    private string? _scanText;
    private string? _message;
    private bool _saving;

    public NewRulesPageViewModel(ManagerContext context, Project project, Func<DateTimeOffset>? now = null, Action? open = null,
        ITrainNavigator? navigator = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(project);
        _context = context;
        _project = project;
        _open = open;
        _navigator = navigator;
        _now = now ?? (() => DateTimeOffset.Now);
        Analysis = new CommentAnalysisService(context.Environment);
        SelectAllCommand = new RelayCommand(() => SetAll(true), () => Rows.Count > 0);
        ClearCommand = new RelayCommand(() => SetAll(false), () => _all.Exists(r => r.IsChosen));
        ScanCommand = new RelayCommand(Scan);
        FindCommand = new AsyncCommand(FindAsync, () => _all.Exists(r => r.IsChosen));
        FindCommand.Failed += (_, ex) => Message = ex.Message;
        FindHereCommand = new AsyncCommand(FindHereAsync, () => _all.Exists(r => r.IsChosen) && _pending is null);
        FindHereCommand.Failed += (_, ex) => Message = ex.Message;
        StartCommand = new AsyncCommand(StartAsync, () => _pending is not null);
        StartCommand.Failed += (_, ex) => Message = ex.Message;
        CancelCommand = new RelayCommand(() => Pending = null, () => _pending is not null);
        CreateCommand = new AsyncCommand(CreateAsync, () => ChosenOf(c => c.CoveredBy is null) > 0);
        CreateCommand.Failed += (_, ex) => Message = ex.Message;
        AddCasesCommand = new AsyncCommand(AddCasesAsync, () => ChosenOf(c => c.CoveredBy is not null) > 0);
        AddCasesCommand.Failed += (_, ex) => Message = ex.Message;
        SkipCommand = new RelayCommand(SkipChosen, () => ChosenOf(_ => true) > 0);
        ShowAnalysis(Analysis.Load(project));
        Scan();
    }

    /// <summary>The analysis without OpenCode.</summary>
    public CommentAnalysisService Analysis { get; }

    public string ProjectName => _project.Name;

    /// <summary>Months of the period: 3, 6 or 12 (chips); a change scans again.</summary>
    public int Months
    {
        get => _months;
        set
        {
            if (Periods.Contains(value) && Set(ref _months, value))
            {
                Scan();
            }
        }
    }

    /// <summary>Shows only people whose name contains the text.</summary>
    public string Filter
    {
        get => _filter;
        set
        {
            if (Set(ref _filter, value ?? ""))
            {
                Show();
            }
        }
    }

    /// <summary>The people as shown: alphabetical, filtered.</summary>
    public ObservableCollection<ReviewerRow> Rows { get; } = [];

    /// <summary>"12 people in 40 completed pull requests · 3 chosen".</summary>
    public string? ScanText
    {
        get => _scanText;
        private set => Set(ref _scanText, value);
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    /// <summary>"Rule discovery: 3 reviewers".</summary>
    public string ChosenText => string.Create(CultureInfo.InvariantCulture, $"{_all.Count(r => r.IsChosen)} chosen");

    public RelayCommand SelectAllCommand { get; }

    public RelayCommand ClearCommand { get; }

    /// <summary>Scans again (after a period change it runs by itself).</summary>
    public RelayCommand ScanCommand { get; }

    /// <summary>Collects the chosen people's comments locally (no model) and opens OpenCode with the discovery skill.</summary>
    public AsyncCommand FindCommand { get; }

    /// <summary>Collects the comments (no model) and shows what reading them costs; "Start" confirms it.</summary>
    public AsyncCommand FindHereCommand { get; }

    /// <summary>Reads the collected comments with the model after the estimate was shown.</summary>
    public AsyncCommand StartCommand { get; }

    public RelayCommand CancelCommand { get; }

    /// <summary>Writes the chosen new candidates as English drafts with a synthetic bad and good case and measures them.</summary>
    public AsyncCommand CreateCommand { get; }

    /// <summary>Adds the chosen covered candidates as cases of the rule that checks them.</summary>
    public AsyncCommand AddCasesCommand { get; }

    /// <summary>Notes the chosen candidates in evaluation/discovery.md, so they do not come back.</summary>
    public RelayCommand SkipCommand { get; }

    /// <summary>"Find candidates · ≈ 0.12 USD" from the comments collected last time, or "Find candidates".</summary>
    public string FindLabel
    {
        get
        {
            var estimate = Analysis.Estimate(_project);
            return estimate.Comments > 0 && estimate.Cost.Usd is { } usd
                ? string.Create(CultureInfo.InvariantCulture, $"Find candidates · ≈ {usd:0.00} USD")
                : "Find candidates";
        }
    }

    /// <summary>The estimate waiting for "Start"; null when nothing waits.</summary>
    public AnalysisEstimate? Pending
    {
        get => _pending;
        private set
        {
            if (Set(ref _pending, value))
            {
                OnPropertyChanged(nameof(PendingText));
                OnPropertyChanged(nameof(HasPending));
                Refresh();
            }
        }
    }

    public bool HasPending => _pending is not null;

    /// <summary>"Read 42 review comments with gpt-4.1-mini? At most 3 model calls · about 0.05 USD".</summary>
    public string? PendingText => _pending is null ? null
        : string.Create(CultureInfo.InvariantCulture, $"Read {_pending.Comments} review comments with {_pending.Model ?? "the default model"}? {_pending.Cost.Text}");

    /// <summary>New rules and candidates an existing rule covers, as shown in the table.</summary>
    public ObservableCollection<CandidateRow> Candidates { get; } = [];

    /// <summary>Candidates below the thresholds of yaar.json, shown folded.</summary>
    public ObservableCollection<CandidateRow> Singles { get; } = [];

    public bool HasCandidates => Candidates.Count > 0 || Singles.Count > 0;

    /// <summary>"Last analysis 2026-12-21 08:10 · 4 of 5 comments name a problem · 2 calls · 0.01 USD".</summary>
    public string? AnalysisText
    {
        get => _analysisText;
        private set => Set(ref _analysisText, value);
    }

    /// <summary>"Create 2 drafts and measure".</summary>
    public string CreateLabel
    {
        get
        {
            var count = ChosenOf(c => c.CoveredBy is null);
            return string.Create(CultureInfo.InvariantCulture, $"Create {count} {(count == 1 ? "draft" : "drafts")} and measure");
        }
    }

    /// <summary>"Add 1 as cases".</summary>
    public string AddCasesLabel => string.Create(CultureInfo.InvariantCulture, $"Add {ChosenOf(c => c.CoveredBy is not null)} as cases");

    /// <summary>"Skip 3".</summary>
    public string SkipLabel => string.Create(CultureInfo.InvariantCulture, $"Skip {ChosenOf(_ => true)}");

    /// <summary>Reads who opened review threads in the completed pull requests of the period, as a job
    /// (decision 68).</summary>
    public void Scan()
    {
        var project = _project;
        var to = _now();
        var from = DiscoveryService.Start(to, _months);
        var discovery = _context.Discovery;
        Loading = LoadAsJob(_context.Jobs, "Read who wrote review comments in " + project.Name,
            (step, cancel) => discovery.Reviewers(project, from, to, step, cancel),
            scan => Apply(scan, null), problem => Apply(null, problem), canStop: true, _open);
    }

    private void Apply(ReviewerScan? scan, string? problem)
    {
        var chosen = DiscoveryService.Chosen(_project.Rules);
        var found = scan?.Reviewers ?? [];
        var rows = found.Select(r => new ReviewerRow(r, chosen.Any(c => c.Id.Equals(r.Id, StringComparison.OrdinalIgnoreCase)), true, Save)).ToList();
        rows.AddRange(chosen.Where(c => !found.Any(r => r.Id.Equals(c.Id, StringComparison.OrdinalIgnoreCase)))
            .Select(c => new ReviewerRow(c, true, false, Save)));
        _all = [.. rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)];
        ScanText = scan is null
            ? "Pull requests not readable: " + problem
            : string.Create(CultureInfo.InvariantCulture, $"{found.Count} people wrote review comments in {scan.PullRequests} completed pull requests of the last {_months} months.");
        Show();
    }

    private void Show()
    {
        Rows.Clear();
        foreach (var row in _all.Where(r => _filter.Length == 0 || r.Name.Contains(_filter, StringComparison.CurrentCultureIgnoreCase)))
        {
            Rows.Add(row);
        }

        Refresh();
    }

    private void SetAll(bool chosen)
    {
        _saving = true;
        foreach (var row in Rows)
        {
            row.IsChosen = chosen;
        }

        _saving = false;
        Save();
    }

    /// <summary>A tick saves <c>discovery.reviewers</c> at once; committing goes with the other rule changes (Push).</summary>
    private void Save()
    {
        if (_saving)
        {
            return;
        }

        try
        {
            DiscoveryService.SaveChosen(_project.Rules, [.. _all.Where(r => r.IsChosen).Select(r => r.Reviewer)]);
            Message = "Saved in yaar.json · " + ChosenText + ". Push it with the rule branch on the Rules page.";
            _context.Log.Info("discovery", $"{_project.Name}: {ChosenText}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _context.Log.Warning("discovery", "reviewers not saved", ex);
            Message = "Not saved: " + ex.Message;
        }

        Refresh();
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(ChosenText));
        SelectAllCommand.Refresh();
        ClearCommand.Refresh();
        FindCommand.Refresh();
        FindHereCommand.Refresh();
        StartCommand.Refresh();
        CancelCommand.Refresh();
        RefreshChoice();
    }

    private void RefreshChoice()
    {
        OnPropertyChanged(nameof(CreateLabel));
        OnPropertyChanged(nameof(AddCasesLabel));
        OnPropertyChanged(nameof(SkipLabel));
        CreateCommand.Refresh();
        AddCasesCommand.Refresh();
        SkipCommand.Refresh();
    }

    private int ChosenOf(Func<CommentCandidate, bool> which) =>
        Candidates.Concat(Singles).Count(r => r.IsChosen && which(r.Candidate));

    private List<string> Chosen(Func<CommentCandidate, bool> which) =>
        [.. Candidates.Concat(Singles).Where(r => r.IsChosen && which(r.Candidate)).Select(r => r.Key)];

    /// <summary>Shows an analysis: new ones ticked, covered ones not, single comments folded.</summary>
    private void ShowAnalysis(CommentAnalysis? analysis)
    {
        Candidates.Clear();
        Singles.Clear();
        if (analysis is not null)
        {
            foreach (var candidate in analysis.Candidates.Where(c => c.Kind != CandidateKind.Single))
            {
                Candidates.Add(new CandidateRow(candidate, candidate.Kind == CandidateKind.New, RefreshChoice));
            }

            foreach (var candidate in analysis.Of(CandidateKind.Single))
            {
                Singles.Add(new CandidateRow(candidate, false, RefreshChoice));
            }

            var cost = analysis.CostUsd is { } usd ? string.Create(CultureInfo.InvariantCulture, $" · {usd:0.00} USD") : "";
            var skipped = analysis.Skipped > 0 ? string.Create(CultureInfo.InvariantCulture, $" · {analysis.Skipped} skipped before left out") : "";
            AnalysisText = string.Create(CultureInfo.InvariantCulture,
                $"Last analysis {analysis.Time.ToLocalTime():yyyy-MM-dd HH:mm} · {analysis.Problems} of {analysis.Comments} comments name a problem · {analysis.Calls} calls{cost}{skipped}");
        }
        else
        {
            AnalysisText = null;
        }

        OnPropertyChanged(nameof(HasCandidates));
        OnPropertyChanged(nameof(FindLabel));
        RefreshChoice();
    }

    private async Task FindHereAsync()
    {
        var project = _project;
        var to = _now();
        var from = DiscoveryService.Start(to, _months);
        var discovery = _context.Discovery;
        var analysis = Analysis;
        var estimate = await _context.Jobs.Run("Collect review comments of " + project.Name, (step, cancel) =>
        {
            discovery.Collect(project, from, to, null, sinceLast: false, step, cancel);
            return analysis.Estimate(project);
        }, canStop: true);
        if (estimate.Comments == 0)
        {
            Message = "The chosen people wrote no review comments in the period.";
            return;
        }

        Message = null;
        Pending = estimate;
    }

    private async Task StartAsync()
    {
        var project = _project;
        var analysis = Analysis;
        var now = _now();
        Pending = null;
        var result = await _context.Jobs.Run("Find rule candidates in " + project.Name,
            (step, cancel) => analysis.Analyze(project, now, step, cancel), canStop: true, _open);
        ShowAnalysis(result);
        Message = result.Candidates.Count == 0 ? "No candidates: the comments name no problem a rule could check." : null;
        _context.Log.Info("discovery", string.Create(CultureInfo.InvariantCulture, $"{project.Name}: {result.Candidates.Count} candidates from {result.Comments} comments"));
    }

    private async Task CreateAsync()
    {
        var project = _project;
        var analysis = Analysis;
        var keys = Chosen(c => c.CoveredBy is null);
        var today = DateOnly.FromDateTime(_now().Date);
        var result = await _context.Jobs.Run("Write draft rules in " + project.Name,
            (step, cancel) => analysis.CreateDrafts(project, keys, today, step, cancel), canStop: true);
        ShowAnalysis(Analysis.Load(project));
        Message = (result.Drafts.Count == 0 ? "No draft written." : "Drafts written: " + string.Join(", ", result.Drafts.Select(d => d.RuleId)) + ". Measuring them in the gym.")
            + (result.Problems.Count == 0 ? "" : " Not written: " + string.Join("; ", result.Problems));
        if (result.Drafts.Count > 0)
        {
            _navigator?.Measure([.. result.Drafts.Select(d => d.RuleId)]);
        }
    }

    private async Task AddCasesAsync()
    {
        var project = _project;
        var analysis = Analysis;
        var keys = Chosen(c => c.CoveredBy is not null);
        var today = DateOnly.FromDateTime(_now().Date);
        var result = await _context.Jobs.Run("Add cases from review comments in " + project.Name,
            (step, cancel) => analysis.AddAsCases(project, keys, today, step, cancel), canStop: true);
        ShowAnalysis(Analysis.Load(project));
        Message = (result.Cases.Count == 0 ? "No case added." : "Cases added to " + string.Join(", ", result.Cases.Select(c => c.RuleId).Distinct(StringComparer.Ordinal)) + "; measure the rules again in the gym.")
            + (result.Problems.Count == 0 ? "" : " Not added: " + string.Join("; ", result.Problems));
    }

    private void SkipChosen()
    {
        try
        {
            var titles = Analysis.Skip(_project, Chosen(_ => true), DateOnly.FromDateTime(_now().Date));
            ShowAnalysis(Analysis.Load(_project));
            Message = "Skipped: " + string.Join("; ", titles) + ". Noted in " + CommentAnalysisService.SkippedFile + "; push it with the rule branch.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Message = "Not skipped: " + ex.Message;
        }
    }

    private async Task FindAsync()
    {
        var project = _project;
        var to = _now();
        var from = DiscoveryService.Start(to, _months);
        var discovery = _context.Discovery;
        var collected = await _context.Jobs.Run("Collect review comments of " + project.Name,
            (step, cancel) => discovery.Collect(project, from, to, null, sinceLast: false, step, cancel), canStop: true);
        var estimate = collected.Usd is { } usd
            ? string.Create(CultureInfo.InvariantCulture, $", about {collected.Tokens} tokens, about {usd:0.00} USD with {collected.Model}")
            : string.Create(CultureInfo.InvariantCulture, $", about {collected.Tokens} tokens");
        var prompt = string.Create(CultureInfo.InvariantCulture,
            $"Use the skill yaar-rule-discovery for project {project.Name}: the review comments of the last {_months} months are collected in {collected.File} ({collected.Kept} comments). Find rule candidates and show them as a table.");
        var opened = await OpenCodeLauncher.OpenAsync(_context, project, prompt);
        Message = string.Create(CultureInfo.InvariantCulture, $"{collected.Kept} review comments from {collected.PullRequests} pull requests kept on this computer{estimate}. ") + opened;
    }
}
