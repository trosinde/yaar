using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>A pull request of a review results file in the preview.</summary>
public sealed class ReviewImportRowViewModel : ObservableObject
{
    private readonly Action _changed;
    private bool _isChosen;

    public ReviewImportRowViewModel(ReviewImportRow row, Action changed)
    {
        ArgumentNullException.ThrowIfNull(row);
        Row = row;
        _changed = changed;
        _isChosen = row.ChosenAtFirst;
    }

    public ReviewImportRow Row { get; }

    /// <summary>"PR 42 · Add the invoice export".</summary>
    public string Name => Row.PullRequest > 0 ? string.Create(CultureInfo.InvariantCulture, $"PR {Row.PullRequest} · {Row.Title}") : "–";

    public string State => Row.StateText;

    public bool CanChoose => Row.CanChoose;

    public bool IsChosen
    {
        get => _isChosen;
        set
        {
            if (Set(ref _isChosen, value && CanChoose))
            {
                _changed();
            }
        }
    }

    /// <summary>"3 findings · a1b2c3d4 · 2026-12-20 14:00", or why it cannot be imported.</summary>
    public string InFile => Row.Blocked ?? string.Create(CultureInfo.InvariantCulture,
        $"{Row.Findings} findings · {Short(Row.SourceCommit)} · {Local(Row.Saved)}{(Row.History > 0 ? $" · {Row.History} earlier" : "")}");

    public string Here => Row.LocalSaved is { } saved ? Local(saved) : "–";

    private static string Short(string commit) => commit.Length > 8 ? commit[..8] : commit;

    internal static string Local(DateTimeOffset time) => time.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}

/// <summary>Settings › "Export and import" › Review results (change add-review-transfer, decision 123): the saved reviews of a
/// project as one file for another computer or YAAR Web, and the way back with a preview. Imported reviews cost nothing here.</summary>
public sealed class ReviewTransferViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private string? _project;
    private DateTime? _since;
    private string? _exportMessage;
    private string? _exportProblem;
    private string? _exported;
    private string? _fileText;
    private string? _importProblem;
    private string? _result;
    private ReviewImportPlan? _plan;

    public ReviewTransferViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        ExportCommand = new AsyncCommand(ExportAsync, () => _project is not null);
        ExportCommand.Failed += (_, ex) => ExportProblem = ex.Message;
        ShowInFolderCommand = new RelayCommand(() => _context.Shell.OpenUrl(Path.GetDirectoryName(_exported!)!), () => _exported is not null);
        ChooseCommand = new AsyncCommand(ChooseAsync);
        ChooseCommand.Failed += (_, ex) => ImportProblem = ex.Message;
        ImportCommand = new AsyncCommand(ImportAsync, () => Chosen > 0);
        ImportCommand.Failed += (_, ex) => ImportProblem = ex.Message;
        CancelCommand = new RelayCommand(Close);
        Refresh();
    }

    // Export

    public ObservableCollection<string> Projects { get; } = [];

    public string? Project
    {
        get => _project;
        set
        {
            if (Set(ref _project, value))
            {
                ExportCommand.Refresh();
            }
        }
    }

    /// <summary>Only pull requests reviewed on or after this day; null for all.</summary>
    public DateTime? Since
    {
        get => _since;
        set => Set(ref _since, value);
    }

    public string? ExportMessage
    {
        get => _exportMessage;
        private set => Set(ref _exportMessage, value);
    }

    public string? ExportProblem
    {
        get => _exportProblem;
        private set => Set(ref _exportProblem, value);
    }

    public bool HasExported => _exported is not null;

    public AsyncCommand ExportCommand { get; }

    public RelayCommand ShowInFolderCommand { get; }

    // Import

    public string? FileText
    {
        get => _fileText;
        private set => Set(ref _fileText, value);
    }

    public ObservableCollection<ReviewImportRowViewModel> Rows { get; } = [];

    public bool HasPreview => _plan is not null;

    private int Chosen => Rows.Count(r => r.IsChosen);

    /// <summary>"Import 3 pull requests".</summary>
    public string ImportLabel => Chosen == 1 ? "Import 1 pull request" : string.Create(CultureInfo.InvariantCulture, $"Import {Chosen} pull requests");

    public string? ImportProblem
    {
        get => _importProblem;
        private set => Set(ref _importProblem, value);
    }

    public string? Result
    {
        get => _result;
        private set => Set(ref _result, value);
    }

    public AsyncCommand ChooseCommand { get; }

    public AsyncCommand ImportCommand { get; }

    public RelayCommand CancelCommand { get; }

    /// <summary>Reviews were written: the review pages read them again.</summary>
    public event EventHandler? Imported;

    /// <summary>The section is shown again: projects may have been added.</summary>
    public void Refresh()
    {
        var names = ProjectService.List(_context.ProjectsFile).Select(p => p.Name).ToList();
        Projects.Clear();
        foreach (var name in names)
        {
            Projects.Add(name);
        }

        Project = _project is not null && names.Contains(_project, StringComparer.Ordinal) ? _project : names.FirstOrDefault();
    }

    private async Task ExportAsync()
    {
        ExportMessage = null;
        ExportProblem = null;
        DateTimeOffset? since = _since is { } day
            ? new DateTimeOffset(day.Date, TimeZoneInfo.Local.GetUtcOffset(day.Date))
            : null;

        var project = ProjectService.Find(_context.ProjectsFile, _project!);
        var transfer = _context.ReviewTransfer;
        if (_context.Shell.ChooseFileToSave(transfer.SuggestedName(project.Name), TransferFileKind.ReviewResults) is not { } file)
        {
            return;
        }

        var done = await _context.Jobs.Run("Export review results", (_, _) =>
            transfer.Export(file, project.Name, [project.Repository], new ReviewExportOptions(Since: since)));
        _exported = done.File;
        _context.Log.Info("reviews", string.Create(CultureInfo.InvariantCulture, $"review results exported: {done.PullRequests} pull requests, {done.Reviews} reviews"));
        ExportMessage = done.PullRequests == 0
            ? "Saved, but there was no saved review to export."
            : string.Create(CultureInfo.InvariantCulture, $"Saved: {done.PullRequests} pull requests, {done.Reviews} reviews.");
        OnPropertyChanged(nameof(HasExported));
        ShowInFolderCommand.Refresh();
    }

    private async Task ChooseAsync()
    {
        if (_context.Shell.ChooseFileToOpen(TransferFileKind.ReviewResults) is not { } file)
        {
            return;
        }

        Close();
        Result = null;
        var repositories = ProjectService.List(_context.ProjectsFile).Select(p => p.Repository).ToList();
        var transfer = _context.ReviewTransfer;
        var plan = await _context.Jobs.Run("Read review results", (_, _) => transfer.Open(file, repositories));
        _plan = plan;
        FileText = $"{Path.GetFileName(file)} · project {(plan.Project.Length > 0 ? plan.Project : "?")} · exported {ReviewImportRowViewModel.Local(plan.Exported)}";
        foreach (var row in plan.Rows)
        {
            Rows.Add(new ReviewImportRowViewModel(row, OnChosen));
        }

        OnPropertyChanged(nameof(HasPreview));
        OnChosen();
    }

    private async Task ImportAsync()
    {
        ImportProblem = null;
        if (_context.Jobs.Running > 0)
        {
            ImportProblem = "Reviews, measurements or other jobs are running. Import when they are done.";
            return;
        }

        var plan = _plan!;
        var chosen = Rows.Where(r => r.IsChosen).Select(r => r.Row.Key).ToList();
        var transfer = _context.ReviewTransfer;
        var done = await _context.Jobs.Run("Import review results", (step, _) => transfer.Import(plan, chosen, step.Report));
        _context.Log.Info("reviews", string.Create(CultureInfo.InvariantCulture, $"review results imported: {done.PullRequests} pull requests, {done.Reviews} reviews"));
        Close();
        Result = done.PullRequests == 0
            ? "Nothing was imported."
            : string.Create(CultureInfo.InvariantCulture, $"Imported {done.PullRequests} pull requests. Their findings are in Review; they cost nothing on this computer.");
        Imported?.Invoke(this, EventArgs.Empty);
    }

    private void OnChosen()
    {
        OnPropertyChanged(nameof(ImportLabel));
        ImportCommand.Refresh();
    }

    private void Close()
    {
        _plan = null;
        FileText = null;
        ImportProblem = null;
        Rows.Clear();
        OnPropertyChanged(nameof(HasPreview));
        OnChosen();
    }
}
