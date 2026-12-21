using System.Reflection;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Models;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Settings › "Export and import" (change add-settings-transfer, decision 88).</summary>
public sealed class SettingsTransferViewModelTests : IDisposable
{
    private readonly TestManager _old = new();
    private readonly TestManager _new = new();

    public void Dispose()
    {
        _old.Dispose();
        _new.Dispose();
    }

    private string File => Path.Join(_old.Root, "my.yaar-settings");

    private static async Task<(MainViewModel Main, SettingsTransferViewModel Transfer)> Open(TestManager manager)
    {
        var main = new MainViewModel(manager.Context(), new UpdateViewModel(new FakeUpdates("0.5.0", installed: false), manager.Shell, () => 0));
        await main.Picker.Loading;
        main.OpenSettings(SettingsViewModel.TransferSection);
        var settings = Assert.IsType<SettingsViewModel>(main.Page);
        Assert.Equal(SettingsViewModel.TransferSection, settings.Section);
        return (main, settings.Transfer);
    }

    private async Task<string?> ExportedFromTheOldComputer(bool withKey)
    {
        _old.WithModels().WithProject("demo", _old.DemoCopy());
        _old.Keys.Write(ProtectedKeyStore.Target("YAAR_API_KEY"), "synthetic-test-key");
        var (_, transfer) = await Open(_old);
        transfer.IncludeKey = withKey;
        string? password = null;
        if (withKey)
        {
            transfer.GenerateCommand.Execute(null);
            password = transfer.Generated!;
        }

        _old.Shell.Chosen = File;
        await transfer.ExportCommand.ExecuteAsync();
        Assert.Null(transfer.ExportProblem);
        Assert.StartsWith(withKey ? "Saved. Valid until " : "Saved. The file does not expire.", transfer.ExportMessage, StringComparison.Ordinal);
        Assert.Equal("", transfer.Password);
        Assert.Equal(password, transfer.Generated);
        return password;
    }

    [Fact]
    public async Task New_computer_imports_everything_from_the_assistant()
    {
        var password = await ExportedFromTheOldComputer(withKey: true);
        var main = new MainViewModel(_new.Context(), new UpdateViewModel(new FakeUpdates("0.5.0", installed: false), _new.Shell, () => 0));
        var setup = Assert.IsType<SetupAssistantViewModel>(main.Page);
        Assert.True(setup.ShowsImport);
        setup.ImportCommand.Execute(null);
        var settings = Assert.IsType<SettingsViewModel>(main.Page);
        var transfer = settings.Transfer;
        _new.Shell.Chosen = File;

        transfer.ChooseCommand.Execute(null);
        Assert.Contains("valid until", transfer.FileText, StringComparison.Ordinal);
        Assert.True(transfer.AsksPassword);
        transfer.ImportPassword = "a wrong password";
        await transfer.OpenCommand.ExecuteAsync();
        Assert.Equal("Wrong password or damaged file.", transfer.ImportProblem);
        Assert.True(transfer.AsksPassword);
        transfer.ImportPassword = password!;
        await transfer.OpenCommand.ExecuteAsync();

        Assert.Null(transfer.ImportProblem);
        Assert.True(transfer.DeleteAfter);
        Assert.Equal(new[] { "Model source", "API key", "Project demo" }, transfer.Rows.Select(r => r.Name));
        Assert.Equal("Import 3 entries", transfer.ImportLabel);
        var project = transfer.Rows[2];
        Assert.True(project.NeedsFolder);
        _new.Shell.Chosen = _new.DemoCopy();
        project.ChooseFolderCommand.Execute(null);
        await transfer.ImportCommand.ExecuteAsync();

        Assert.Null(transfer.ImportProblem);
        Assert.EndsWith("The settings file was deleted.", transfer.Result, StringComparison.Ordinal);
        Assert.False(System.IO.File.Exists(File));
        Assert.True(main.Access.IsAvailable);
        Assert.Equal("demo", main.Picker.Current?.Name);
        Assert.Equal("https://llm.example.local/v1", settings.ModelSource.Endpoint);
        Assert.Equal("Key stored (encrypted)", settings.ModelSource.KeyState);
        Assert.Equal((StepState.Done, StepState.Done), (settings.Steps[0].State, settings.Steps[2].State));
        transfer.AssistantCommand.Execute(null);
        Assert.IsType<SetupAssistantViewModel>(main.Page);
    }

    [Fact]
    public async Task Import_without_the_key_ends_without_model_access()
    {
        Assert.Null(await ExportedFromTheOldComputer(withKey: false));
        var (main, transfer) = await Open(_new);
        _new.Shell.Chosen = File;
        transfer.ChooseCommand.Execute(null);
        await transfer.OpenCommand.LastRun;
        Assert.False(transfer.DeleteAfter);
        await transfer.ImportCommand.ExecuteAsync();

        Assert.Contains(transfer.Open, o => o.StartsWith("Enter the API key", StringComparison.Ordinal));
        Assert.Equal(ModelAccessState.KeyMissing, main.Access.State);
        Assert.True(System.IO.File.Exists(File));
    }

    [Fact]
    public async Task Imported_automation_stays_off_and_is_not_written_back()
    {
        _old.WithModels().WithProject("demo", _old.DemoCopy());
        var (oldMain, export) = await Open(_old);
        oldMain.Automation.Save(new AutomationSettings(Scheduled: true, Times: "06:00", Polling: true));
        _old.Shell.Chosen = File;
        await export.ExportCommand.ExecuteAsync();
        var (main, transfer) = await Open(_new);
        _new.Shell.Chosen = File;
        transfer.ChooseCommand.Execute(null);
        await transfer.OpenCommand.LastRun;

        await transfer.ImportCommand.ExecuteAsync();
        main.Navigate("todo"); // writes manager.json

        var settings = ManagerSettings.Load(Path.Join(_new.Root, ManagerSettings.FileName)).Automation!;
        Assert.Equal((false, false, "06:00"), (settings.Scheduled, settings.Polling, settings.Times));
        Assert.Equal("06:00", main.Automation.Settings.Times);
    }

    [Fact]
    public async Task Password_is_needed_only_with_the_key()
    {
        _old.WithModels().WithKey().WithProject("demo", _old.DemoCopy());
        var (_, transfer) = await Open(_old);
        Assert.False(transfer.IncludeKey);
        Assert.StartsWith("The file holds no key, needs no password and does not expire.", transfer.KeyNote, StringComparison.Ordinal);
        Assert.True(transfer.ExportCommand.CanExecute(null));
        transfer.IncludeKey = true;
        Assert.Equal("Everyone with this file and the password can read the keys: the API key and the results keys. The file expires after 24 hours.", transfer.KeyNote);
        Assert.False(transfer.ExportCommand.CanExecute(null));

        _old.Shell.Chosen = File;
        transfer.Password = "synthetic password 1";
        transfer.Repeat = "synthetic password 2";
        await transfer.ExportCommand.ExecuteAsync();
        Assert.Equal("The two passwords differ.", transfer.ExportProblem);
        transfer.Password = transfer.Repeat = "short";
        await transfer.ExportCommand.ExecuteAsync();
        Assert.StartsWith("The password needs at least 12 characters.", transfer.ExportProblem, StringComparison.Ordinal);
        Assert.False(System.IO.File.Exists(File));
    }

    [Fact]
    public async Task Unticking_the_key_clears_the_passwords()
    {
        _old.WithModels().WithKey();
        var (_, transfer) = await Open(_old);
        transfer.IncludeKey = true;
        transfer.GenerateCommand.Execute(null);
        Assert.NotNull(transfer.Generated);

        transfer.IncludeKey = false;

        Assert.Equal(("", "", null), (transfer.Password, transfer.Repeat, transfer.Generated));
        Assert.True(transfer.ExportCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_file_without_password_opens_the_preview_directly()
    {
        Assert.Null(await ExportedFromTheOldComputer(withKey: false));
        var (_, transfer) = await Open(_new);
        _new.Shell.Chosen = File;

        transfer.ChooseCommand.Execute(null);
        await transfer.OpenCommand.LastRun;

        Assert.EndsWith("no password · no expiry", transfer.FileText, StringComparison.Ordinal);
        Assert.False(transfer.AsksPassword);
        Assert.True(transfer.HasPreview);
        Assert.Null(transfer.ImportProblem);
    }

    [Fact]
    public async Task Without_a_key_it_cannot_be_included()
    {
        _old.WithModels();
        var (_, transfer) = await Open(_old);
        transfer.IncludeKey = true;
        Assert.False(transfer.IncludeKey);
        Assert.StartsWith("No API key or results key stored.", transfer.KeyNote, StringComparison.Ordinal);
    }

    /// <summary>Who adds a setting decides here whether it travels (design D6).</summary>
    [Fact]
    public void Every_property_is_listed()
    {
        Assert.Equal(Names<ManagerSettings>(), TransferredManagerSettings.Travelling.Concat(TransferredManagerSettings.Staying).Order(StringComparer.Ordinal));
        Assert.Equal(ManagerSettings.FileName, TransferredManagerSettings.FileName);

        string[] staying = ["Paused"];
        var samples = new System.Text.Json.Nodes.JsonNode[] { true, 5, 0.5m, "07:10" };
        var travelling = Names<AutomationSettings>().Where(name => samples.Any(v => TransferredManagerSettings.AutomationValue(name, v) is not null)).ToList();
        Assert.Equal(Names<AutomationSettings>().Except(staying), travelling);
        Assert.Equal(new[] { "Branch", "Name", "Repository", "Rules", "RulesBranch", "RulesRepository" }, Names<Project>());
        Assert.Equal(new[] { "Authors", "Default", "LastPosts" }, Names<PostingPolicy>());
        Assert.Equal(new[] { "ApiKeyEnvironmentVariable", "BaseUrl", "Copilot", "Prices" }, Names<ModelSettings>());

        static IReadOnlyList<string> Names<T>() =>
            [.. typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite).Select(p => p.Name).Order(StringComparer.Ordinal)];
    }
}
