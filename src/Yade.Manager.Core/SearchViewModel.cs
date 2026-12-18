using System.Collections.ObjectModel;
using Yade.Application;
using Yade.Core;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Core;

/// <summary>A hit of the search: a rule of the current project or a project.</summary>
public sealed record SearchHit(string Kind, string Title, string Detail, RuleRow? Rule = null, Project? Project = null);

/// <summary>Ctrl+K (requirement "Search"): rules of the current project by id or a word of the title, and projects by
/// name. Enter opens the first hit.</summary>
public sealed class SearchViewModel : BusyViewModel
{
    private const int MaxHits = 12;
    private readonly ProjectPickerViewModel _picker;
    private readonly Action<SearchHit> _open;
    private string _query = "";
    private IReadOnlyList<RuleRow> _rules = [];

    public SearchViewModel(ProjectPickerViewModel picker, Action<SearchHit> open)
    {
        ArgumentNullException.ThrowIfNull(picker);
        _picker = picker;
        _open = open;
        _picker.CurrentChanged += (_, _) => LoadRules();
        OpenCommand = new RelayCommand(hit => Open(hit as SearchHit ?? (Hits.Count > 0 ? Hits[0] : null)));
        LoadRules();
    }

    public string Query
    {
        get => _query;
        set
        {
            if (Set(ref _query, value ?? ""))
            {
                Refresh();
            }
        }
    }

    public ObservableCollection<SearchHit> Hits { get; } = [];

    public RelayCommand OpenCommand { get; }

    public void Refresh()
    {
        Hits.Clear();
        var words = _query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
        {
            return;
        }

        foreach (var rule in Rules().Where(r => Matches(words, r.Id, r.Title)).Take(MaxHits))
        {
            Hits.Add(new SearchHit("Rule", $"{rule.Id} {rule.Title}", $"{rule.Category} · {rule.Status} · {rule.Level} · {rule.Severity}", Rule: rule));
        }

        foreach (var project in _picker.Projects.Where(p => Matches(words, p.Name, p.Repository)).Take(MaxHits - Hits.Count))
        {
            Hits.Add(new SearchHit("Project", project.Name, project.Repository, Project: project));
        }
    }

    private void Open(SearchHit? hit)
    {
        if (hit is not null)
        {
            _open(hit);
            Query = "";
        }
    }

    private IReadOnlyList<RuleRow> Rules() => _rules;

    /// <summary>Reads the rules of the current project in the background; the hits follow when they are there.</summary>
    private void LoadRules()
    {
        var project = _picker.Current;
        if (project is null || !Directory.Exists(project.Rules))
        {
            _rules = [];
            return;
        }

        Loading = LoadLatest("Reading rules …", () =>
        {
            try
            {
                return ProjectService.Overview(project.Rules, activeOnly: false).Rows;
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException)
            {
                return (IReadOnlyList<RuleRow>)[];
            }
        }, rows =>
        {
            _rules = rows;
            Refresh();
        });
    }

    private static bool Matches(string[] words, params string[] fields) =>
        words.All(w => fields.Any(f => f.Contains(w, StringComparison.OrdinalIgnoreCase)));
}
