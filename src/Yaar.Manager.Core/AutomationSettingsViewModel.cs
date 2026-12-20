using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>One line of "Posting per author": the author (or "Everyone else"), Allow / Ask / Block and the last post.</summary>
public sealed class PostingRowViewModel(string author, PostingRule rule, string lastPosted, bool isDefault, Action<PostingRowViewModel> changed)
    : ObservableObject
{
    private PostingRule _rule = rule;

    public string Author { get; } = author;

    public bool IsDefault { get; } = isDefault;

    public string LastPosted { get; } = lastPosted;

    public PostingRule Rule
    {
        get => _rule;
        set
        {
            if (Set(ref _rule, value))
            {
                OnPropertyChanged(nameof(IsAllow));
                OnPropertyChanged(nameof(IsAsk));
                OnPropertyChanged(nameof(IsBlock));
                changed(this);
            }
        }
    }

    public bool IsAllow
    {
        get => _rule == PostingRule.Allow;
        set
        {
            if (value)
            {
                Rule = PostingRule.Allow;
            }
        }
    }

    public bool IsAsk
    {
        get => _rule == PostingRule.Ask;
        set
        {
            if (value)
            {
                Rule = PostingRule.Ask;
            }
        }
    }

    public bool IsBlock
    {
        get => _rule == PostingRule.Block;
        set
        {
            if (value)
            {
                Rule = PostingRule.Block;
            }
        }
    }
}

/// <summary>Settings › Automation and posting (requirements "Scheduled run", "Polling and statistics", "Posting per
/// author", "Pause automation"), as the design board "Settings".</summary>
public sealed class AutomationSettingsViewModel : ObservableObject
{
    public const string EveryoneElse = "Everyone else";

    public static readonly IReadOnlyList<string> RuleOptions = ["observe + released", "released only"];

    private readonly ManagerContext _context;
    private readonly AutomationController _automation;
    private bool _scheduled;
    private string _times = "";
    private string _rules = RuleOptions[0];
    private string _budget = "";
    private bool _skipUnchanged;
    private bool _collectStats;
    private string _statsTime = "";
    private bool _polling;
    private string _pollMinutes = "";
    private string _parallel = "";
    private string _newAuthor = "";
    private string? _message;

    public AutomationSettingsViewModel(ManagerContext context, AutomationController automation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(automation);
        _context = context;
        _automation = automation;
        SaveCommand = new RelayCommand(Save);
        PauseCommand = new RelayCommand(() => _automation.SetPaused(!_automation.Paused));
        RunNowCommand = new AsyncCommand(() => _automation.RunAsync("by hand"), () => !_automation.Paused);
        AddAuthorCommand = new RelayCommand(AddAuthor, () => _newAuthor.Trim().Length > 0);
        RemoveAuthorCommand = new RelayCommand(r => RemoveAuthor((PostingRowViewModel)r!), r => r is PostingRowViewModel { IsDefault: false });
        _automation.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AutomationController.Paused))
            {
                OnPropertyChanged(nameof(PauseLabel));
                RunNowCommand.Refresh();
            }
            else if (e.PropertyName == nameof(AutomationController.LastSummary))
            {
                OnPropertyChanged(nameof(LastRun));
            }
        };
        Load();
    }

    /// <summary>"Run automation now" needs model access (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    public bool Scheduled { get => _scheduled; set => Set(ref _scheduled, value); }

    /// <summary>"07:10, 13:10".</summary>
    public string Times { get => _times; set => Set(ref _times, value ?? ""); }

    /// <summary>"observe + released" or "released only".</summary>
    public string Rules { get => _rules; set => Set(ref _rules, RuleOptions.Contains(value) ? value : RuleOptions[0]); }

    /// <summary>"0.50"; empty for no limit.</summary>
    public string Budget { get => _budget; set => Set(ref _budget, value ?? ""); }

    public bool SkipUnchanged { get => _skipUnchanged; set => Set(ref _skipUnchanged, value); }

    public bool CollectStats { get => _collectStats; set => Set(ref _collectStats, value); }

    public string StatsTime { get => _statsTime; set => Set(ref _statsTime, value ?? ""); }

    public bool Polling { get => _polling; set => Set(ref _polling, value); }

    public string PollMinutes { get => _pollMinutes; set => Set(ref _pollMinutes, value ?? ""); }

    /// <summary>"4": model calls at the same time for reviews and measurements (change add-manager-parallel).</summary>
    public string Parallel { get => _parallel; set => Set(ref _parallel, value ?? ""); }

    public ObservableCollection<PostingRowViewModel> Authors { get; } = [];

    public string NewAuthor
    {
        get => _newAuthor;
        set
        {
            Set(ref _newAuthor, value ?? "");
            AddAuthorCommand.Refresh();
        }
    }

    public string? Message { get => _message; private set => Set(ref _message, value); }

    public string PauseLabel => _automation.Paused ? "Resume automation" : "Pause automation";

    /// <summary>The summary of the last automatic run in this session.</summary>
    public string LastRun => _automation.LastSummary ?? "No automatic run since the manager started.";

    public RelayCommand SaveCommand { get; }

    public RelayCommand PauseCommand { get; }

    public AsyncCommand RunNowCommand { get; }

    public RelayCommand AddAuthorCommand { get; }

    public RelayCommand RemoveAuthorCommand { get; }

    /// <summary>Takes over what an import wrote: the fields, and the Windows task, which an import always switches off.</summary>
    public void Reload()
    {
        _automation.Save(_automation.Settings);
        Load();
    }

    private void Load()
    {
        var s = _automation.Settings;
        Scheduled = s.Scheduled;
        Times = s.Times;
        Rules = s.ReleasedOnly ? RuleOptions[1] : RuleOptions[0];
        Budget = s.Budget is { } budget and > 0m ? budget.ToString("0.00", CultureInfo.InvariantCulture) : "";
        SkipUnchanged = s.SkipUnchanged;
        CollectStats = s.CollectStats;
        StatsTime = s.StatsTime;
        Polling = s.Polling;
        PollMinutes = s.PollMinutes.ToString(CultureInfo.InvariantCulture);
        Parallel = s.Parallel.ToString(CultureInfo.InvariantCulture);
        LoadAuthors();
    }

    private void LoadAuthors()
    {
        var policy = PostingStore.Load(_context.PostingFile);
        Authors.Clear();
        foreach (var (author, rule) in (policy.Authors ?? new Dictionary<string, PostingRule>()).OrderBy(a => a.Key, StringComparer.CurrentCultureIgnoreCase))
        {
            Authors.Add(new PostingRowViewModel(author, rule, LastPosted(policy, author), false, Changed));
        }

        Authors.Add(new PostingRowViewModel(EveryoneElse, policy.Default, "default", true, Changed));
    }

    private static string LastPosted(PostingPolicy policy, string author) =>
        policy.LastPosts is not null && policy.LastPosts.TryGetValue(author, out var last)
            ? last.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " · #" + last.PullRequest.ToString(CultureInfo.InvariantCulture)
            : "–";

    private void Changed(PostingRowViewModel row)
    {
        var policy = PostingStore.Load(_context.PostingFile);
        policy = row.IsDefault ? policy with { Default = row.Rule } : policy.With(row.Author, row.Rule);
        PostingStore.Save(_context.PostingFile, policy);
        _context.Log.Info("posting", $"{row.Author}: {row.Rule}");
        Message = $"{row.Author}: {row.Rule}.";
    }

    private void AddAuthor()
    {
        var author = _newAuthor.Trim();
        var policy = PostingStore.Load(_context.PostingFile);
        PostingStore.Save(_context.PostingFile, policy.With(author, policy.Default));
        _context.Log.Info("posting", $"{author} added ({policy.Default})");
        NewAuthor = "";
        LoadAuthors();
    }

    private void RemoveAuthor(PostingRowViewModel row)
    {
        PostingStore.Save(_context.PostingFile, PostingStore.Load(_context.PostingFile).Without(row.Author));
        _context.Log.Info("posting", row.Author + " removed");
        LoadAuthors();
    }

    private void Save()
    {
        try
        {
            decimal? budget = _budget.Trim().Length == 0 ? null
                : decimal.TryParse(_budget.Replace("USD", "", StringComparison.OrdinalIgnoreCase).Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value >= 0
                    ? value
                    : throw new ArgumentException("budget: a number of USD like 0.50, or empty for no limit");
            var minutes = int.TryParse(_pollMinutes, NumberStyles.None, CultureInfo.InvariantCulture, out var m) ? m
                : throw new ArgumentException("minutes: a whole number like 15");
            var parallel = int.TryParse(_parallel, NumberStyles.None, CultureInfo.InvariantCulture, out var p) && p is >= 1 and <= AutomationSettings.MaxParallel ? p
                : throw new ArgumentException("model calls at the same time: 1 to 16");
            if (!TimeOnly.TryParse(_statsTime, CultureInfo.InvariantCulture, out _))
            {
                throw new ArgumentException("statistics: a time like 18:00");
            }

            _automation.Save(_automation.Settings with
            {
                Scheduled = _scheduled, Times = _times, ReleasedOnly = _rules == RuleOptions[1], Budget = budget, SkipUnchanged = _skipUnchanged,
                CollectStats = _collectStats, StatsTime = _statsTime, Polling = _polling, PollMinutes = minutes, Parallel = parallel,
            });
            Message = _scheduled
                ? "Saved. Scheduled run on weekdays at " + string.Join(", ", AutomationSettings.ParseTimes(_times).Select(t => t.ToString("HH:mm", CultureInfo.InvariantCulture))) + "."
                : "Saved. No scheduled run.";
        }
        catch (ArgumentException ex)
        {
            Message = ex.Message;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _context.Log.Error("automation", "task scheduler", ex);
            Message = "Saved, but the task scheduler refused: " + ex.Message;
        }
    }
}

/// <summary>Settings › Notifications (requirement "Notifications").</summary>
public sealed class NotificationSettingsViewModel : ObservableObject
{
    private readonly AutomationController _automation;

    public NotificationSettingsViewModel(AutomationController automation)
    {
        ArgumentNullException.ThrowIfNull(automation);
        _automation = automation;
    }

    /// <summary>After an automatic run with new critical or major findings.</summary>
    public bool NotifySevere
    {
        get => _automation.Settings.NotifySevere;
        set
        {
            _automation.Save(_automation.Settings with { NotifySevere = value });
            OnPropertyChanged();
        }
    }

    /// <summary>After an automatic run that left findings for you.</summary>
    public bool NotifyWaiting
    {
        get => _automation.Settings.NotifyWaiting;
        set
        {
            _automation.Save(_automation.Settings with { NotifyWaiting = value });
            OnPropertyChanged();
        }
    }
}
