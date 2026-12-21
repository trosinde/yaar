using System.Collections.ObjectModel;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>One side of an assistant card on Settings › AI assistants: state, folder and the ways to set it up.</summary>
public sealed class AssistantSideViewModel : ObservableObject
{
    private readonly AssistantsViewModel _page;

    internal AssistantSideViewModel(AssistantsViewModel page, AssistantSide side)
    {
        _page = page;
        Side = side;
        SetUpCommand = new RelayCommand(() => _page.SetUp(this), () => Side.Folder is not null);
        RemoveCommand = new RelayCommand(() => _page.Remove(this), () => Side is { Folder: not null, Installed: > 0 });
        CopyCommandCommand = new RelayCommand(() => _page.Copy(_page.Service.Command(Side.Folder!), "Command copied."), () => Side.Folder is not null);
        CopyPromptCommand = new RelayCommand(() => _page.Copy(_page.Service.SetupPrompt(Side.Folder!), "Setup prompt copied: paste it into " + Side.Name + "."), () => Side.Folder is not null);
        SaveZipsCommand = new RelayCommand(() => _page.SaveZips(), () => Side.Folder is null);
    }

    public AssistantSide Side { get; }

    public string Name => Side.Name;

    /// <summary>"set up · 12 skills", "update · 10 of 12", "not set up", or how Claude Desktop takes them.</summary>
    public string StateText => Side.State switch
    {
        "set up" => $"set up · {Side.Installed} skills",
        "update" => $"update · {Side.Installed} of {Side.Shipped}",
        "zip" => "skills as zip files",
        _ => "not set up",
    };

    public bool IsSetUp => Side.State == "set up";

    public string Folder => Side.Folder ?? "no skills folder";

    public string? Note => Side.Note;

    public bool HasFolder => Side.Folder is not null;

    public RelayCommand SetUpCommand { get; }

    public RelayCommand RemoveCommand { get; }

    public RelayCommand CopyCommandCommand { get; }

    public RelayCommand CopyPromptCommand { get; }

    public RelayCommand SaveZipsCommand { get; }
}

/// <summary>A card: the tool with its command-line and desktop side.</summary>
public sealed record AssistantCardViewModel(string Tool, AssistantSideViewModel Cli, AssistantSideViewModel Desktop);

/// <summary>Settings › AI assistants (change add-assistant-setup, decision 121), like "MCP clients" of the owner's MCP
/// servers: one card each for Claude, GitHub Copilot and OpenCode with a command-line and a desktop side; set up with one
/// click, a command to copy or a setup prompt to paste, then the test question. Only <c>yaar-*</c> folders change.</summary>
public sealed class AssistantsViewModel : ObservableObject
{
    private readonly IShell _shell;
    private string? _message;

    public AssistantsViewModel(IShell shell, AssistantSetupService service)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(service);
        _shell = shell;
        Service = service;
        CopyQuestionCommand = new RelayCommand(() => Copy(AssistantSetupService.TestQuestion, "Test question copied."));
        Refresh();
    }

    public AssistantSetupService Service { get; }

    public ObservableCollection<AssistantCardViewModel> Cards { get; } = [];

    public static string TestQuestion => AssistantSetupService.TestQuestion;

    public RelayCommand CopyQuestionCommand { get; }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    /// <summary>Reads the state of every side again.</summary>
    public void Refresh()
    {
        Cards.Clear();
        foreach (var card in Service.Cards())
        {
            Cards.Add(new AssistantCardViewModel(card.Tool, new AssistantSideViewModel(this, card.Cli), new AssistantSideViewModel(this, card.Desktop)));
        }
    }

    internal void SetUp(AssistantSideViewModel side) => Act(() =>
    {
        var count = Service.SetUp(side.Side.Folder!);
        return $"{side.Name}: {count} YAAR skills set up in {side.Side.Folder}. Ask the test question in {side.Name}.";
    });

    internal void Remove(AssistantSideViewModel side) => Act(() =>
    {
        var count = Service.Remove(side.Side.Folder!);
        return $"{side.Name}: {count} YAAR skills removed; other skills stay.";
    });

    internal void SaveZips() => Act(() =>
    {
        if (_shell.ChooseFolder("Folder for the skill zip files") is not { } folder)
        {
            return null;
        }

        var files = Service.SaveZips(folder);
        return $"{files.Count} zip files saved in {folder}. Add each one as a skill in Claude Desktop.";
    });

    internal void Copy(string text, string message)
    {
        _shell.CopyText(text);
        Message = message;
    }

    private void Act(Func<string?> action)
    {
        try
        {
            if (action() is { } message)
            {
                Message = message;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Message = "Not done: " + ex.Message;
        }

        Refresh();
    }
}
