using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Core.Transfer;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>An entry of the preview before an import: what it is, what is here and what is in the file.</summary>
public sealed class TransferRowViewModel : ObservableObject
{
    private readonly Action _changed;
    private bool _isChosen;
    private string _folder = "";

    public TransferRowViewModel(TransferEntry entry, IShell shell, Action changed)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entry = entry;
        _changed = changed;
        _isChosen = entry.ChosenAtFirst;
        ChooseFolderCommand = new RelayCommand(() => Folder = shell.ChooseFolder("Rule folder of " + entry.Name) ?? Folder, () => entry.NeedsFolder);
    }

    public TransferEntry Entry { get; }

    public string Name => Entry.Key;

    /// <summary>"new", "changed" or "same".</summary>
    public string State => Entry.Blocked is not null ? "not possible" : Entry.State switch
    {
        TransferState.New => "new",
        TransferState.Changed => "changed",
        _ => "same",
    };

    public bool CanChoose => Entry.Blocked is null && Entry.State != TransferState.Same;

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

    /// <summary>What is in the file, or why the entry cannot be imported.</summary>
    public string InFile => Entry.Blocked ?? Entry.New;

    public string Here => Entry.State == TransferState.New ? "–" : Entry.Old;

    /// <summary>The project has no rule repository: its rules are in a folder of this computer.</summary>
    public bool NeedsFolder => Entry.NeedsFolder && Entry.Blocked is null;

    public string Folder
    {
        get => _folder;
        set => Set(ref _folder, value ?? "");
    }

    public RelayCommand ChooseFolderCommand { get; }
}

/// <summary>Settings › "Export and import" (change add-settings-transfer, decision 88): the settings of this user as one
/// encrypted file, and the way back with a preview. A password and an expiry only with the API key (change
/// change-settings-export-without-key).</summary>
public sealed class SettingsTransferViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private bool _includeKey;
    private string _password = "";
    private string _repeat = "";
    private string? _generated;
    private string? _exportMessage;
    private string? _exportProblem;
    private string? _exported;
    private string _importPassword = "";
    private string? _file;
    private bool _filePassword;
    private string? _fileText;
    private string? _importProblem;
    private string? _result;
    private bool _deleteAfter;
    private SettingsImportPlan? _plan;

    public SettingsTransferViewModel(ManagerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        GenerateCommand = new RelayCommand(Generate);
        CopyCommand = new RelayCommand(() => _context.Shell.CopyText(_generated!), () => _generated is not null);
        ExportCommand = new AsyncCommand(ExportAsync, () => !_includeKey || _password.Length > 0);
        ExportCommand.Failed += (_, ex) => ExportProblem = ex.Message;
        ShowInFolderCommand = new RelayCommand(() => _context.Shell.OpenUrl(Path.GetDirectoryName(_exported!)!), () => _exported is not null);
        ChooseCommand = new RelayCommand(Choose);
        OpenCommand = new AsyncCommand(OpenAsync, () => _file is not null && (!_filePassword || _importPassword.Length > 0));
        OpenCommand.Failed += (_, ex) => Fail(ex);
        ImportCommand = new AsyncCommand(ImportAsync, () => Chosen > 0);
        ImportCommand.Failed += (_, ex) => Fail(ex);
        CancelCommand = new RelayCommand(Close);
        AssistantCommand = new RelayCommand(() => AssistantRequested?.Invoke(this, EventArgs.Empty));
    }

    // Export

    /// <summary>There is a key to take along: the API key or a results key of a project (change add-review-results-sync).</summary>
    public bool HasApiKey => _context.Transfer.HasKeys;

    /// <summary>The note below "Include keys": what the file holds and how long it is valid.</summary>
    public string KeyNote => !HasApiKey ? "No API key or results key stored. " + WithoutKeyNote
        : _includeKey ? "Everyone with this file and the password can read the keys: the API key and the results keys. The file expires after 24 hours."
        : WithoutKeyNote;

    private const string WithoutKeyNote =
        "The file holds no key, needs no password and does not expire. Everyone with YAAR can read it: projects, repository addresses, model source, prices and YAAR servers.";

    /// <summary>The API key travels; only then a password is asked for and the file expires (design D1 and D4).</summary>
    public bool IncludeKey
    {
        get => _includeKey;
        set
        {
            if (Set(ref _includeKey, value && HasApiKey))
            {
                if (!_includeKey)
                {
                    // Nothing stays in memory unseen once the password fields are gone.
                    Generated = null;
                    Password = "";
                    Repeat = "";
                }

                OnPropertyChanged(nameof(KeyNote));
                ExportCommand.Refresh();
            }
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (Set(ref _password, value ?? ""))
            {
                if (_password.Length > 0 && _password != _generated)
                {
                    Generated = null; // typed over
                }

                ExportCommand.Refresh();
            }
        }
    }

    public string Repeat
    {
        get => _repeat;
        set => Set(ref _repeat, value ?? "");
    }

    /// <summary>The generated password, shown once so the user can keep it.</summary>
    public string? Generated
    {
        get => _generated;
        private set
        {
            if (Set(ref _generated, value))
            {
                CopyCommand.Refresh();
            }
        }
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

    public RelayCommand GenerateCommand { get; }

    public RelayCommand CopyCommand { get; }

    public AsyncCommand ExportCommand { get; }

    public RelayCommand ShowInFolderCommand { get; }

    public bool HasExported => _exported is not null;

    // Import

    /// <summary>"yaar-2026-12-20.yaar-settings · exported 2026-12-20 12:00 · valid until 2026-12-21 12:00".</summary>
    public string? FileText
    {
        get => _fileText;
        private set => Set(ref _fileText, value);
    }

    /// <summary>A valid file with a password was chosen and waits for it; a file without one opens the preview directly.</summary>
    public bool AsksPassword => _file is not null && _plan is null && _filePassword;

    public string ImportPassword
    {
        get => _importPassword;
        set
        {
            if (Set(ref _importPassword, value ?? ""))
            {
                OpenCommand.Refresh();
            }
        }
    }

    public ObservableCollection<TransferRowViewModel> Rows { get; } = [];

    public bool HasPreview => _plan is not null;

    public bool DeleteAfter
    {
        get => _deleteAfter;
        set => Set(ref _deleteAfter, value);
    }

    private int Chosen => Rows.Count(r => r.IsChosen);

    /// <summary>"Import 3 entries".</summary>
    public string ImportLabel => Chosen == 1 ? "Import 1 entry" : string.Create(CultureInfo.InvariantCulture, $"Import {Chosen} entries");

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

    /// <summary>What is left to do after the import.</summary>
    public ObservableCollection<string> Open { get; } = [];

    public RelayCommand ChooseCommand { get; }

    public AsyncCommand OpenCommand { get; }

    public AsyncCommand ImportCommand { get; }

    public RelayCommand CancelCommand { get; }

    /// <summary>"Open setup assistant" after an import: it shows what is still missing.</summary>
    public RelayCommand AssistantCommand { get; }

    /// <summary>The settings on disk changed.</summary>
    public event EventHandler? Imported;

    public event EventHandler? AssistantRequested;

    /// <summary>The section is shown again: a key may have been stored or removed.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(HasApiKey));
        OnPropertyChanged(nameof(KeyNote));
        IncludeKey = _includeKey;
    }

    private void Generate()
    {
        var password = SettingsFile.NewPassword();
        Generated = password;
        Password = password;
        Repeat = password;
    }

    private async Task ExportAsync()
    {
        ExportMessage = null;
        ExportProblem = null;
        if (_includeKey)
        {
            SettingsFile.CheckPassword(_password);
            if (_password != _repeat)
            {
                ExportProblem = "The two passwords differ.";
                return;
            }
        }

        if (_context.Shell.ChooseFileToSave(_context.Transfer.SuggestedName) is not { } file)
        {
            return;
        }

        var options = new SettingsExportOptions(_includeKey ? _password : null, _includeKey);
        var transfer = _context.Transfer;
        var done = await _context.Jobs.Run("Export settings", (_, _) => transfer.Export(file, options));
        _exported = done.File;
        _context.Log.Info("settings", string.Create(CultureInfo.InvariantCulture, $"settings exported: {done.Entries} entries, API key {(done.WithApiKey ? "included" : "not included")}"));
        ExportMessage = (done.Expires is { } expires ? $"Saved. Valid until {Local(expires)}." : "Saved. The file does not expire.")
            + (done.WithApiKey ? " YAAR cannot recover the password." : "")
            + (done.LeftOut.Count > 0 ? " Left out: " + string.Join("; ", done.LeftOut) + "." : "");
        Password = "";
        Repeat = "";
        OnPropertyChanged(nameof(HasExported));
        ShowInFolderCommand.Refresh();
    }

    private void Choose()
    {
        if (_context.Shell.ChooseFileToOpen() is not { } file)
        {
            return;
        }

        Close();
        Result = null;
        Open.Clear();
        try
        {
            var header = _context.Transfer.Check(file);
            _file = file;
            _filePassword = header.HasPassword;
            FileText = $"{Path.GetFileName(file)} · exported {Local(header.Created)} · "
                + (!header.HasPassword && header.Expires is null ? "no password · no expiry"
                    : header.Expires is { } expires ? "valid until " + Local(expires) : "no expiry");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Fail(ex);
        }

        OnPropertyChanged(nameof(AsksPassword));
        OpenCommand.Refresh();
        if (_file is not null && !_filePassword)
        {
            // Nothing to type: straight to the preview (design D4).
            OpenCommand.Execute(null);
        }
    }

    private async Task OpenAsync()
    {
        ImportProblem = null;
        var (file, password, transfer) = (_file!, _importPassword, _context.Transfer);
        var plan = await _context.Jobs.Run("Read settings file", (_, _) => transfer.Open(file, password));
        ImportPassword = "";
        _plan = plan;
        DeleteAfter = plan.WithApiKey;
        Rows.Clear();
        foreach (var entry in plan.Entries)
        {
            Rows.Add(new TransferRowViewModel(entry, _context.Shell, OnChosen));
        }

        OnPropertyChanged(nameof(HasPreview));
        OnPropertyChanged(nameof(AsksPassword));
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
        var chosen = Rows.Where(r => r.IsChosen).Select(r => r.Entry.Key).ToList();
        var folders = Rows.Where(r => r.NeedsFolder && r.Folder.Length > 0).ToDictionary(r => r.Entry.Name, r => r.Folder, StringComparer.Ordinal);
        var (transfer, delete) = (_context.Transfer, _deleteAfter);
        var done = await _context.Jobs.Run("Import settings", (step, _) =>
            transfer.Import(plan, chosen, folders, delete, step.Report, _context.ReloadSettings));
        _context.Log.Info("settings", string.Create(CultureInfo.InvariantCulture, $"settings imported: {done.Imported.Count} entries, API key {(done.Imported.Contains("API key") ? "included" : "not included")}"));
        Close();
        Result = (done.Imported.Count == 0 ? "Nothing was imported." : "Imported: " + string.Join(", ", done.Imported) + ".") + (done.FileDeleted ? " The settings file was deleted." : "");
        Open.Clear();
        foreach (var line in done.Open)
        {
            Open.Add(line);
        }

        Imported?.Invoke(this, EventArgs.Empty);
    }

    private void OnChosen()
    {
        OnPropertyChanged(nameof(ImportLabel));
        ImportCommand.Refresh();
    }

    private void Fail(Exception ex)
    {
        // After a wrong password the file stays chosen, so it can be typed again.
        if (ex is SettingsFileException { Problem: not SettingsFileProblem.WrongPasswordOrDamaged })
        {
            Close();
        }

        ImportProblem = ex.Message;
    }

    private void Close()
    {
        _file = null;
        _filePassword = false;
        _plan = null;
        FileText = null;
        ImportProblem = null;
        ImportPassword = "";
        Rows.Clear();
        OnPropertyChanged(nameof(AsksPassword));
        OnPropertyChanged(nameof(HasPreview));
        OnChosen();
        OpenCommand.Refresh();
    }

    private static string Local(DateTimeOffset time) => time.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
