using Yaar.Application;
using Yaar.Core;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Setup assistant, settings, OpenCode check and updates (tasks 4.1–4.4, 6.3).</summary>
public sealed class SetupAndSettingsTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    /// <summary>The settings of a window on the test data; the setup assistant works on their forms.</summary>
    private SettingsViewModel Settings()
    {
        var context = _manager.Context();
        var picker = new ProjectPickerViewModel(context);
        return new SettingsViewModel(context, picker, new UpdateViewModel(new FakeUpdates("0.4.0", installed: false), _manager.Shell, () => 0),
            new AutomationController(context, () => [.. picker.Projects], (_, _) => { }));
    }

    private SetupAssistantViewModel Assistant(SettingsViewModel? settings = null) => new(_manager.Context(), settings ?? Settings());

    private string ModelsFile => _manager.Variables["YAAR_MODELS"]!;

    [Fact]
    public void Assistant_steps_are_the_first_settings_sections()
    {
        Assert.Equal(new[] { "Model source", "Models", "Project", "Gym models", "OpenCode", "Shared results" }, SetupAssistantViewModel.StepTitles);
        Assert.Equal(SetupAssistantViewModel.StepTitles, SettingsViewModel.Sections.Take(6));
        Assert.Equal(new[] { "AI assistants", "Automation and posting", "Notifications", "Repository cache", "Export and import", "About and updates" }, SettingsViewModel.Sections.Skip(6));
    }

    [Fact]
    public void Ai_assistants_set_up_the_skills_per_tool_and_copy_prompt_and_zips()
    {
        _manager.WithModels().WithProject("app");
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.5.0", installed: false), _manager.Shell, () => 0));
        main.OpenSettings(SettingsViewModel.AssistantsSection);
        var settings = Assert.IsType<SettingsViewModel>(main.Page);
        var page = settings.Assistants;
        Assert.Equal(SettingsViewModel.AssistantsSection, settings.Section);
        Assert.Equal(new[] { "Claude", "GitHub Copilot", "OpenCode" }, page.Cards.Select(c => c.Tool));
        var claudeCode = page.Cards[0].Cli;
        Assert.Equal("not set up", claudeCode.StateText);

        claudeCode.SetUpCommand.Execute(null);

        Assert.StartsWith("set up · ", page.Cards[0].Cli.StateText, StringComparison.Ordinal);
        Assert.StartsWith("Claude Code: ", page.Message, StringComparison.Ordinal);
        page.Cards[2].Cli.CopyPromptCommand.Execute(null);
        Assert.Contains(AssistantSetupService.TestQuestion, _manager.Shell.Copied[^1], StringComparison.Ordinal);
        var desktop = page.Cards[0].Desktop;
        Assert.False(desktop.HasFolder);
        _manager.Shell.Chosen = Path.Join(_manager.Root, "zips");
        desktop.SaveZipsCommand.Execute(null);
        Assert.NotEmpty(Directory.GetFiles(Path.Join(_manager.Root, "zips"), "yaar-*.zip"));
    }

    [Fact]
    public async Task Model_source_step_asks_for_endpoint_and_key_and_stores_them_on_next()
    {
        var setup = Assistant();
        var source = setup.Settings.ModelSource;
        source.Source = ModelSourceFormViewModel.EndpointSource;

        Assert.Equal("Step 1 of 6", setup.StepText);
        Assert.Equal("More in Settings › Model source: key variable, clear key", setup.DetailsText);
        Assert.Equal((StepState.Missing, "No model source yet"), (setup.Steps[0].State, setup.Steps[0].Text));
        Assert.False(setup.NextCommand.CanExecute(null));
        Assert.False(setup.GoToCommand.CanExecute(setup.Steps[1]));

        source.Endpoint = "https://llm.example.local/";
        source.Key = "synthetic-test-key";
        Assert.True(setup.NextCommand.CanExecute(null));
        await setup.NextCommand.ExecuteAsync();

        Assert.Equal("Models", setup.StepTitle);
        Assert.Equal("Step 2 of 6", setup.StepText);
        Assert.Equal("Key stored (encrypted)", source.KeyState);
        Assert.Equal("", source.Key);
        Assert.Equal("https://llm.example.local/v1", SetupService.CurrentEndpoint(ModelsFile));
        Assert.Equal((StepState.Done, "Endpoint with API key"), (setup.Steps[0].State, setup.Steps[0].Text));
        Assert.True(setup.GoToCommand.CanExecute(setup.Steps[2]));
        Assert.False(setup.GoToCommand.CanExecute(setup.Steps[3])); // the project is missing
    }

    [Fact]
    public async Task Model_source_step_needs_nothing_else_for_copilot_only()
    {
        var setup = Assistant();
        setup.Settings.ModelSource.Source = ModelSourceFormViewModel.CopilotSource;
        Assert.False(setup.Settings.ModelSource.UsesEndpoint);

        await setup.NextCommand.ExecuteAsync();

        Assert.Equal("Models", setup.StepTitle);
        Assert.Equal(2, SetupService.CurrentModelSource(ModelsFile).Choice);
        Assert.True(setup.Settings.ModelCheck.UsesCopilot);
        setup.BackCommand.Execute(null);
        Assert.Equal("Model source", setup.StepTitle);
    }

    [Fact]
    public async Task Model_source_step_rejects_an_endpoint_with_credentials()
    {
        var setup = Assistant();
        var source = setup.Settings.ModelSource;
        source.Source = ModelSourceFormViewModel.EndpointSource;
        source.Endpoint = "https://user:secret@llm.example.local";
        source.Key = "synthetic-test-key";

        await setup.NextCommand.ExecuteAsync();

        Assert.Equal("Model source", setup.StepTitle);
        Assert.Contains("without credentials", source.Problem, StringComparison.Ordinal);
        Assert.False(File.Exists(ModelsFile));
    }

    [Fact]
    public async Task Model_check_without_key_names_the_problem()
    {
        _manager.WithModels();
        var check = new ModelCheckViewModel(_manager.Context());
        Assert.Equal((StepState.Unknown, "Not checked yet"), (check.State, check.StateText));

        await check.CheckCommand.ExecuteAsync();

        Assert.Equal("No API key.", check.Problem);
        Assert.Contains("YAAR_API_KEY", check.Hint, StringComparison.Ordinal);
        Assert.Equal((StepState.Missing, "No API key."), (check.State, check.StateText));
    }

    [Fact]
    public async Task Model_check_is_remembered_until_the_source_changes()
    {
        _manager.WithEndpoint(FakeEndpoint.Correct());
        var settings = Settings();

        await settings.ModelCheck.CheckCommand.ExecuteAsync();

        Assert.Equal(4, settings.ModelCheck.Models.Count);
        Assert.Equal(StepState.Done, settings.Steps[1].State);
        Assert.EndsWith("of 4 models available", settings.Steps[1].Text, StringComparison.Ordinal);
        var again = Settings();
        Assert.Equal(settings.Steps[1].Text, again.Steps[1].Text);

        again.ModelSource.Endpoint = "https://other.example.local";
        again.ModelSource.SaveCommand.Execute(null);
        Assert.Equal((StepState.Unknown, "Not checked yet"), (again.Steps[1].State, again.Steps[1].Text));
    }

    [Fact]
    public async Task Shared_results_need_https_and_a_key()
    {
        _manager.WithProject("demo", _manager.DemoCopy());
        var settings = Settings();
        await Task.Yield();
        settings.Show(SettingsViewModel.SharedResultsSection);
        var server = settings.ResultsServer;
        Assert.Equal("Shared results of demo", server.Heading);
        Assert.Equal("demo", server.ServerProject);

        server.Address = "http://yaar.example.local";
        Assert.False(server.Save());
        Assert.Contains("Only https://", server.Problem, StringComparison.Ordinal);

        server.Address = "https://yaar.example.local:8443";
        Assert.False(server.Save());
        Assert.Contains("results key", server.Problem, StringComparison.Ordinal);

        server.Key = "yaar_rk_synthetic-results-key";
        Assert.True(server.Save());
        Assert.Equal("yaar_rk_synthetic-results-key", _manager.Keys.Read(ReviewResultsSync.KeyTarget("demo")));
        Assert.Equal((StepState.Done, "Shared with demo"), (settings.Steps[5].State, settings.Steps[5].Text));
        Assert.Equal("stored – paste to replace", server.KeyState);
    }

    [Fact]
    public async Task Assistant_goes_from_the_project_over_the_gym_models_to_done()
    {
        _manager.WithEndpoint(FakeEndpoint.Correct());
        var rules = _manager.DemoCopy();
        var settings = Settings();
        var setup = Assistant(settings);
        var finished = false;
        setup.Finished += (_, _) => finished = true;
        setup.Open(2);
        Assert.Equal("New project", settings.Projects.Form!.Title);
        Assert.False(setup.NextCommand.CanExecute(null));

        settings.Projects.Form.Name = "app";
        settings.Projects.Form.Repository = TestManager.CodeRepository;
        settings.Projects.Form.Folder = Path.Join(_manager.Root, "missing");
        await setup.NextCommand.ExecuteAsync();
        Assert.Equal("Project", setup.StepTitle);
        Assert.Contains("rule repository folder not found", settings.Projects.Form.Problem, StringComparison.Ordinal);

        settings.Projects.Form.Folder = rules;
        await setup.NextCommand.ExecuteAsync();
        Assert.Equal("Gym models", setup.StepTitle);
        Assert.StartsWith("Project 'app' saved and selected. Saved. 5 rules", setup.Note, StringComparison.Ordinal);
        Assert.Equal((StepState.Done, "app"), (setup.Steps[2].State, setup.Steps[2].Text));
        Assert.Single(ProjectService.List(_manager.Variables[ProjectSettings.EnvironmentVariable]!));

        // The models are listed without a click, ticked as in yaar.json.
        await settings.GymModels.OpenCommand.LastRun;
        Assert.True(settings.GymModels.IsOpen);
        Assert.Equal(new[] { "model-a", "model-b" }, settings.GymModels.Choices.Where(c => c.IsSelected).Select(c => c.Model).Order(StringComparer.Ordinal));
        Assert.True(setup.NextCommand.CanExecute(null)); // nothing changed: nothing to save
        settings.GymModels.Choices.Single(c => c.Model == "model-a").IsSelected = false;
        settings.GymModels.Choices.Single(c => c.Model == "model-b").IsSelected = false;
        Assert.False(setup.NextCommand.CanExecute(null));
        settings.GymModels.Choices.Single(c => c.Model == "gpt-4.1-mini").IsSelected = true;
        await setup.NextCommand.ExecuteAsync();

        Assert.Equal("OpenCode", setup.StepTitle);
        Assert.Equal("gpt-4.1-mini", Assert.Single(RuleConfigFile.Settings(rules).GymModels));
        Assert.Equal("1 gym model", setup.Steps[3].Text);
        await settings.OpenCode.Loading;
        Assert.Equal((StepState.Missing, "OpenCode not found"), (setup.Steps[4].State, setup.Steps[4].Text));
        await setup.NextCommand.ExecuteAsync();

        // Step 6, shared results, is optional: "Done" without a server (change add-review-results-sync).
        Assert.Equal("Shared results", setup.StepTitle);
        Assert.Equal((StepState.Unknown, "Optional – not set"), (setup.Steps[5].State, setup.Steps[5].Text));
        Assert.Equal("Done", setup.NextLabel);
        Assert.False(finished);
        await setup.NextCommand.ExecuteAsync();
        Assert.True(finished);
    }

    [Fact]
    public async Task Assistant_shows_the_current_project_and_goes_on_without_saving_it_again()
    {
        _manager.WithModels().WithProject("app");
        var settings = Settings();
        var setup = Assistant(settings);

        setup.Open(2);
        Assert.Equal("Project 'app'", settings.Projects.Form!.Title);
        await settings.Projects.Form.RepositorySettings!.Loading;
        await setup.NextCommand.ExecuteAsync();

        Assert.Equal("Gym models", setup.StepTitle);
        Assert.Null(setup.Note);
        await settings.GymModels.OpenCommand.LastRun;
    }

    [Fact]
    public void Typed_values_stay_between_assistant_and_settings()
    {
        _manager.WithModels().WithProject("app");
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.4.0", installed: false), _manager.Shell, () => 0));
        main.Navigate("setup");
        var setup = Assert.IsType<SetupAssistantViewModel>(main.Page);
        setup.Settings.ModelSource.Endpoint = "https://typed.example.local";

        setup.DetailsCommand.Execute(null);

        var settings = Assert.IsType<SettingsViewModel>(main.Page);
        Assert.Equal("Model source", settings.Section);
        Assert.Equal("https://typed.example.local", settings.ModelSource.Endpoint);
        Assert.Equal("https://llm.example.local/v1", SetupService.CurrentEndpoint(ModelsFile));

        main.OpenSettings("Project");
        Assert.Equal("Project 'app'", settings.Projects.Form!.Title);
        settings.OpenAssistantCommand.Execute(null);
        Assert.Same(setup, main.Page);
        Assert.Equal("Project", setup.StepTitle);
        Assert.Same(settings.Projects.Form, setup.Settings.Projects.Form);

        main.OpenSettings("Repository cache");
        Assert.Null(settings.Step);
        Assert.False(settings.OpenAssistantCommand.CanExecute(null));
    }

    [Fact]
    public async Task Minimum_cases_are_saved_with_the_gym_models_and_kept_by_the_project_settings()
    {
        var rules = _manager.DemoCopy();
        _manager.WithModels().WithProject("app", rules);
        var settings = Settings();
        settings.Show("Project");
        var project = settings.Projects.Form!.RepositorySettings!;
        await project.Loading;
        settings.Show("Gym models");

        settings.GymModels.MinBadCases = "x";
        await settings.GymModels.SaveCasesCommand.ExecuteAsync();
        Assert.StartsWith("Minimum bad cases: expected a whole number", settings.GymModels.CasesMessage, StringComparison.Ordinal);
        settings.GymModels.MinBadCases = "3";
        await settings.GymModels.SaveCasesCommand.ExecuteAsync();
        Assert.StartsWith("Saved in yaar.json and committed (", settings.GymModels.CasesMessage, StringComparison.Ordinal);

        // The project form was opened before; saving it must not bring the old number back.
        project.WikiFolder = "docs/wiki";
        Assert.True(project.HasChanges);
        await project.SaveCommand.ExecuteAsync();

        var saved = RuleConfigFile.Settings(rules);
        Assert.Equal(3, saved.MinBadCases);
        Assert.Equal("docs/wiki", saved.WikiFolder);
        Assert.Equal(2, saved.GymModels.Count);
        Assert.False(project.HasChanges);
    }

    [Fact]
    public void Another_project_form_asks_before_typed_values_go()
    {
        _manager.WithModels().WithProject("app").WithProject("web");
        var context = _manager.Context();
        var picker = new ProjectPickerViewModel(context);
        var projects = new ProjectsSettingsViewModel(context, picker);
        projects.ShowCurrent();
        projects.Form!.Name = "renamed";

        _manager.Shell.Answer = false;
        projects.AddCommand.Execute(null);
        Assert.Equal("renamed", projects.Form.Name);
        Assert.Equal(ProjectsSettingsViewModel.DiscardQuestion, _manager.Shell.Questions[^1]);

        projects.CancelCommand.Execute(null);
        Assert.Equal(picker.Current!.Name, projects.Form.Name);
        projects.AddCommand.Execute(null);
        Assert.Equal("New project", projects.Form.Title);
    }

    [Fact]
    public async Task Opencode_missing_offers_the_download_page_only()
    {
        var openCode = new OpenCodeViewModel(_manager.Context());
        await openCode.Loading;

        Assert.True(openCode.OpenCodeMissing);
        openCode.DownloadCommand.Execute(null);

        Assert.Equal(new[] { "https://opencode.ai/download" }, _manager.Shell.Opened);
        Assert.False(Directory.Exists(_manager.Skills));
    }

    [Fact]
    public async Task Opencode_desktop_and_skills_are_found()
    {
        _manager.InstalledPrograms.Add("OpenCode 1.2.3");
        foreach (var name in new[] { "yaar-review", "yaar-gym", "other" })
        {
            Directory.CreateDirectory(Path.Join(_manager.Skills, name));
            File.WriteAllText(Path.Join(_manager.Skills, name, "SKILL.md"), "synthetic");
        }

        var openCode = new OpenCodeViewModel(_manager.Context());
        await openCode.Loading;

        Assert.Equal("OpenCode Desktop found", openCode.OpenCodeText);
        Assert.Equal("YAAR skills installed (2)", openCode.SkillsText);
        Assert.False(openCode.OpenCodeMissing);
    }

    [Theory]
    [InlineData("opencode://new-session?directory=C%3A%5CTemp", true)]
    [InlineData("https://opencode.ai/download", true)]
    [InlineData(@"C:\Users\max\AppData\Local\yaar\logs", false)]
    [InlineData(@"\\server\share\rules", false)]
    [InlineData("C://odd", false)]
    public void A_link_is_never_taken_for_a_folder(string target, bool link) => Assert.Equal(link, OpenTarget.IsLink(target));

    [Fact]
    public async Task Opencode_is_configured_in_the_assistant_as_in_the_settings()
    {
        _manager.InstalledPrograms.Add("OpenCode 2.1.0");
        var settings = Settings();
        var setup = Assistant(settings);
        var openCode = settings.OpenCode;
        Assert.Same(openCode, setup.Settings.OpenCode);
        Assert.Equal("Automatic", openCode.Way!.Text);

        openCode.Way = null; // a drop-down without a choice changes nothing
        openCode.Way = OpenCodeViewModel.Ways.Single(w => w.Way == OpenCodeWay.DesktopFolder);
        await openCode.TryCommand.ExecuteAsync();

        Assert.StartsWith("opencode://open-project?directory=", Assert.Single(_manager.Shell.Opened), StringComparison.Ordinal);
        Assert.Equal(OpenCodeViewModel.TryPrompt, Assert.Single(_manager.Shell.Copied));
        Assert.Equal(OpenCodeWay.DesktopFolder, _manager.Context().Settings.OpenCodeWay);
        Assert.Contains("\"DesktopFolder\"", File.ReadAllText(_manager.Context().SettingsFile), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Opencode_that_does_not_open_says_why()
    {
        _manager.InstalledPrograms.Add("OpenCode 2.1.0");
        _manager.Shell.Fails = new System.ComponentModel.Win32Exception("No application is associated.");
        var openCode = new OpenCodeViewModel(_manager.Context());

        await openCode.TryCommand.ExecuteAsync();

        Assert.StartsWith("OpenCode did not open: No application is associated.", openCode.TryMessage, StringComparison.Ordinal);
        Assert.Single(_manager.Shell.Copied);
    }

    [Fact]
    public void Variables_for_opencode_are_set_for_the_windows_user_and_removed_again()
    {
        var openCode = new OpenCodeViewModel(_manager.Context()) { VariableName = " HTTPS_PROXY ", VariableValue = "http://proxy.example.local:8080" };
        openCode.SetVariableCommand.Execute(null);

        Assert.Equal("http://proxy.example.local:8080", _manager.WindowsVariables["HTTPS_PROXY"]);
        Assert.Equal(new OpenCodeVariable("HTTPS_PROXY", "http://proxy.example.local:8080"), Assert.Single(openCode.Variables));
        Assert.Empty(openCode.VariableName);
        Assert.DoesNotContain("proxy.example.local", File.ReadAllText(_manager.Context().SettingsFile), StringComparison.Ordinal);

        openCode.VariableName = "OPENCODE_PASSWORD";
        openCode.VariableValue = "synthetic";
        openCode.SetVariableCommand.Execute(null);
        Assert.Contains("looks like a password or key", openCode.VariableMessage, StringComparison.Ordinal);
        Assert.Single(_manager.WindowsVariables);

        openCode.RemoveVariableCommand.Execute(openCode.Variables[0]);
        Assert.Empty(_manager.WindowsVariables);
        Assert.Empty(openCode.Variables);
    }

    [Fact]
    public void A_variable_that_yaar_did_not_set_is_replaced_only_after_a_question()
    {
        _manager.WindowsVariables["HTTPS_PROXY"] = "http://old.example.local";
        _manager.Shell.Answer = false;
        var openCode = new OpenCodeViewModel(_manager.Context()) { VariableName = "HTTPS_PROXY", VariableValue = "http://new.example.local" };

        openCode.SetVariableCommand.Execute(null);

        Assert.StartsWith("HTTPS_PROXY is already set for your Windows user", Assert.Single(_manager.Shell.Questions), StringComparison.Ordinal);
        Assert.Equal("http://old.example.local", _manager.WindowsVariables["HTTPS_PROXY"]);
        Assert.Empty(openCode.Variables);
    }

    [Fact]
    public void Removing_a_project_asks_first_and_forgets_only_the_entry()
    {
        _manager.WithModels().WithProject("app").WithProject("web");
        var context = _manager.Context();
        var picker = new ProjectPickerViewModel(context);
        var projects = new ProjectsSettingsViewModel(context, picker);
        var web = picker.Projects.Single(p => p.Name == "web");

        _manager.Shell.Answer = false;
        projects.RemoveCommand.Execute(web);
        Assert.Equal(2, picker.Projects.Count);

        _manager.Shell.Answer = true;
        projects.RemoveCommand.Execute(web);

        Assert.Equal("Forget project 'web'? Nothing in the repositories is deleted.", _manager.Shell.Questions[^1]);
        Assert.Equal(new[] { "app" }, picker.Projects.Select(p => p.Name));
        Assert.True(Directory.Exists(TestManager.DemoRules()));
    }

    [Fact]
    public async Task Refresh_of_a_project_without_rule_branch_validates_the_rules()
    {
        _manager.WithModels().WithProject("app");
        var context = _manager.Context();
        var picker = new ProjectPickerViewModel(context);
        var projects = new ProjectsSettingsViewModel(context, picker);

        await projects.SyncCommand.ExecuteAsync(picker.Projects[0]);

        Assert.StartsWith("app: ", projects.Message, StringComparison.Ordinal);
        Assert.EndsWith("rules, no errors.", projects.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Editing_a_project_runs_the_checks_and_replaces_a_renamed_entry()
    {
        _manager.WithModels().WithProject("app");
        var context = _manager.Context();
        var picker = new ProjectPickerViewModel(context);
        var projects = new ProjectsSettingsViewModel(context, picker);

        projects.EditCommand.Execute(picker.Projects[0]);
        var form = projects.Form!;
        form.TargetBranch = null; // no Azure DevOps in the tests: without a target branch nothing is read from the server
        form.Name = "app2";
        form.Folder = Path.Join(_manager.Root, "missing");
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Contains("rule repository folder not found", form.Problem, StringComparison.Ordinal);
        Assert.Equal("app", Assert.Single(picker.Projects).Name);

        form.Folder = TestManager.DemoRules();
        await form.SaveCommand.ExecuteAsync(null);

        Assert.Equal("app2", Assert.Single(picker.Projects).Name);
        Assert.Equal("Project 'app2'", projects.Form!.Title);
    }

    [Fact]
    public void Model_source_settings_never_show_the_key()
    {
        _manager.WithModels();
        var settings = new ModelSourceFormViewModel(_manager.Context());
        Assert.Equal("No key yet", settings.KeyState);

        settings.Key = "synthetic-test-key";
        settings.SaveCommand.Execute(null);
        Assert.Equal("Key stored (encrypted)", settings.KeyState);
        Assert.Equal("", settings.Key);

        settings.ClearKeyCommand.Execute(null);
        Assert.Equal("No key yet", settings.KeyState);
        Assert.Equal("Key removed.", settings.Message);
    }

    [Fact]
    public void Key_variable_is_editable_and_checked()
    {
        _manager.WithModels();
        var settings = new ModelSourceFormViewModel(_manager.Context());
        Assert.Equal("YAAR_API_KEY", settings.KeyVariable);

        settings.KeyVariable = "1BAD-NAME";
        settings.SaveCommand.Execute(null);
        Assert.StartsWith("key variable: expected", settings.Problem, StringComparison.Ordinal);
        Assert.Equal("YAAR_API_KEY", SetupService.KeyVariable(ModelsFile));

        settings.KeyVariable = "TEAM_GATEWAY_KEY";
        settings.SaveCommand.Execute(null);
        Assert.Equal("TEAM_GATEWAY_KEY", SetupService.KeyVariable(ModelsFile));
        Assert.Contains("enter it again", settings.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Prices_and_cache_sizes_are_formatted()
    {
        Assert.Equal(new PriceRow("model-a", "0.15", "0.60"), PricesSettingsViewModel.Row(new Yaar.Core.Models.ModelInfo("model-a", null, null, new Yaar.Core.Models.ModelPrice(0.15m, 0.6m))));
        Assert.Equal("no price", PricesSettingsViewModel.Row(new Yaar.Core.Models.ModelInfo("model-b", null, null, null)).Input);
        Assert.Equal("1.5 GB", CacheSettingsViewModel.Size(3L << 29));
        Assert.Equal("2.0 MB", CacheSettingsViewModel.Size(2L << 20));
    }

    [Fact]
    public void Prices_open_the_settings_file_once_it_exists()
    {
        var prices = new PricesSettingsViewModel(_manager.Context());
        Assert.False(prices.OpenFileCommand.CanExecute(null));

        _manager.WithModels();
        prices.OpenFileCommand.Execute(null);

        Assert.Equal(new[] { _manager.Variables["YAAR_MODELS"] }, _manager.Shell.Opened);
    }
}
