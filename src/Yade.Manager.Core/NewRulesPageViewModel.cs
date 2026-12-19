using System.Collections.ObjectModel;
using System.Globalization;
using Yade.Application;
using Yade.Core;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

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

/// <summary>Train › New rules, tab "Review comments" (change add-rule-discovery, decision 64): the scan of who wrote review
/// comments in a period runs by itself on opening; ticks are saved in <c>yade.json</c> at once; "Find candidates in
/// OpenCode" collects the chosen people's comments locally and opens the skill <c>yade-rule-discovery</c>. No counts per
/// person anywhere.</summary>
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
    private List<ReviewerRow> _all = [];
    private int _months = DiscoveryService.DefaultMonths;
    private string _filter = "";
    private string? _scanText;
    private string? _message;
    private bool _saving;

    public NewRulesPageViewModel(ManagerContext context, Project project, Func<DateTimeOffset>? now = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(project);
        _context = context;
        _project = project;
        _now = now ?? (() => DateTimeOffset.Now);
        SelectAllCommand = new RelayCommand(() => SetAll(true), () => Rows.Count > 0);
        ClearCommand = new RelayCommand(() => SetAll(false), () => _all.Exists(r => r.IsChosen));
        ScanCommand = new RelayCommand(Scan);
        FindCommand = new AsyncCommand(FindAsync, () => _all.Exists(r => r.IsChosen));
        FindCommand.Failed += (_, ex) => Message = ex.Message;
        Scan();
    }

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

    /// <summary>Reads who opened review threads in the completed pull requests of the period, in the background.</summary>
    public void Scan()
    {
        var project = _project;
        var to = _now();
        var from = DiscoveryService.Start(to, _months);
        var discovery = _context.Discovery;
        Loading = LoadLatest("Reading who wrote review comments …", (ReviewerScan? scan, string? problem) () =>
        {
            try
            {
                return (discovery.Reviewers(project, from, to), null);
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or ArgumentException or TaskCanceledException)
            {
                _context.Log.Warning("discovery", "reviewers not read", ex);
                return (null, ex.Message);
            }
        }, loaded => Apply(loaded.scan, loaded.problem));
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
            Message = "Saved in yade.json · " + ChosenText + ". Push it with the rule branch on the Rules page.";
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
            $"Use the skill yade-rule-discovery for project {project.Name}: the review comments of the last {_months} months are collected in {collected.File} ({collected.Kept} comments). Find rule candidates and show them as a table.");
        var opened = await OpenCodeLauncher.OpenAsync(_context, project, prompt);
        Message = string.Create(CultureInfo.InvariantCulture, $"{collected.Kept} review comments from {collected.PullRequests} pull requests kept on this computer{estimate}. ") + opened;
    }
}
