using Yade.Application;
using Yade.Core;
using Yade.Manager.Core;

namespace Yade.Manager.Tests;

/// <summary>Setup assistant, settings, OpenCode check and updates (tasks 4.1–4.4, 6.3).</summary>
public sealed class SetupAndSettingsTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    [Fact]
    public void Assistant_has_four_steps_with_an_endpoint()
    {
        var setup = new SetupAssistantViewModel(_manager.Context()) { Source = SetupAssistantViewModel.EndpointSource };

        Assert.Equal(new[] { "Model source", "API key and endpoint", "Model check", "First project" }, SetupAssistantViewModel.StepTitles);
        Assert.Equal("Step 1 of 4", setup.StepText);
        setup.NextCommand.Execute(null);
        Assert.Equal("API key and endpoint", setup.StepTitle);
        Assert.False(setup.NextCommand.CanExecute(null));

        setup.Endpoint = "https://llm.example.local/";
        setup.Key = "synthetic-test-key";
        setup.NextCommand.Execute(null);

        Assert.Equal("Model check", setup.StepTitle);
        Assert.Equal("Step 3 of 4", setup.StepText);
        Assert.Equal("Key stored (encrypted)", setup.KeyState);
        Assert.Equal("", setup.Key);
        Assert.Equal("https://llm.example.local/v1", SetupService.CurrentEndpoint(_manager.Variables["YADE_MODELS"]!));
    }

    [Fact]
    public void Assistant_skips_the_key_step_for_copilot_only()
    {
        var setup = new SetupAssistantViewModel(_manager.Context()) { Source = SetupAssistantViewModel.CopilotSource };

        setup.NextCommand.Execute(null);

        Assert.Equal("Model check", setup.StepTitle);
        Assert.Equal("Step 2 of 3", setup.StepText);
        Assert.Equal(2, SetupService.CurrentModelSource(_manager.Variables["YADE_MODELS"]!).Choice);
        setup.BackCommand.Execute(null);
        Assert.Equal("Model source", setup.StepTitle);
    }

    [Fact]
    public void Assistant_rejects_an_endpoint_with_credentials()
    {
        var setup = new SetupAssistantViewModel(_manager.Context()) { Source = SetupAssistantViewModel.EndpointSource };
        setup.NextCommand.Execute(null);
        setup.Endpoint = "https://user:secret@llm.example.local";
        setup.Key = "synthetic-test-key";

        setup.NextCommand.Execute(null);

        Assert.Equal("API key and endpoint", setup.StepTitle);
        Assert.Contains("without credentials", setup.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Model_check_without_key_names_the_problem()
    {
        _manager.WithModels();
        var setup = new SetupAssistantViewModel(_manager.Context());

        await setup.CheckCommand.ExecuteAsync(null);

        Assert.Equal("No API key.", setup.Problem);
        Assert.Contains("YADE_API_KEY", setup.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task First_project_is_saved_with_the_project_checks_and_shows_the_opencode_hint()
    {
        _manager.WithModels();
        var setup = new SetupAssistantViewModel(_manager.Context());
        var finished = false;
        setup.Finished += (_, _) => finished = true;

        setup.Project.Name = "app";
        setup.Project.Repository = TestManager.CodeRepository;
        setup.Project.Folder = TestManager.DemoRules();
        await setup.Project.SaveCommand.ExecuteAsync(null);

        Assert.Null(setup.Project.Problem);
        Assert.StartsWith("Saved. ", setup.Project.Result, StringComparison.Ordinal);
        Assert.NotNull(setup.GymModels);
        await setup.Assistant!.Loading;
        Assert.Equal("OpenCode not found – rules are improved in OpenCode.", setup.Assistant?.OpenCodeText);
        Assert.Single(ProjectService.List(_manager.Variables[ProjectSettings.EnvironmentVariable]!));
        setup.FinishCommand.Execute(null);
        Assert.True(finished);
    }

    [Fact]
    public async Task Gym_models_of_the_first_project_are_ticked_and_saved()
    {
        _manager.WithEndpoint(FakeEndpoint.Correct());
        var rules = _manager.DemoCopy();
        var picker = new GymModelPickerViewModel(_manager.Context(), rules);
        Assert.False(picker.SaveCommand.CanExecute(null));

        await picker.LoadCommand.ExecuteAsync(null);

        Assert.Equal(4, picker.Choices.Count);
        Assert.Equal(new[] { "model-a", "model-b" }, picker.Choices.Where(c => c.IsSelected).Select(c => c.Model).Order(StringComparer.Ordinal));
        picker.Choices.Single(c => c.Model == "model-b").IsSelected = false;
        picker.Choices.Single(c => c.Model == "gpt-4.1-mini").IsSelected = true;
        picker.SaveCommand.Execute(null);

        Assert.Equal(new[] { "gpt-4.1-mini", "model-a" }, RuleConfigFile.Settings(rules).GymModels.Order(StringComparer.Ordinal));
        Assert.StartsWith("Gym models saved in yade.json: ", picker.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Opencode_missing_offers_the_download_page_only()
    {
        var assistant = new AssistantViewModel(_manager.Context());
        await assistant.Loading;

        Assert.True(assistant.OpenCodeMissing);
        assistant.DownloadCommand.Execute(null);

        Assert.Equal(new[] { "https://opencode.ai/download" }, _manager.Shell.Opened);
        Assert.False(Directory.Exists(_manager.Skills));
    }

    [Fact]
    public async Task Opencode_desktop_and_skills_are_found()
    {
        _manager.InstalledPrograms.Add("OpenCode 1.2.3");
        foreach (var name in new[] { "yade-review", "yade-gym", "other" })
        {
            Directory.CreateDirectory(Path.Join(_manager.Skills, name));
            File.WriteAllText(Path.Join(_manager.Skills, name, "SKILL.md"), "synthetic");
        }

        var assistant = new AssistantViewModel(_manager.Context());
        await assistant.Loading;

        Assert.Equal("OpenCode Desktop found", assistant.OpenCodeText);
        Assert.Equal("YADE skills installed (2)", assistant.SkillsText);
        Assert.False(assistant.OpenCodeMissing);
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
    }

    [Fact]
    public void Model_source_settings_never_show_the_key()
    {
        _manager.WithModels();
        var settings = new ModelSourceSettingsViewModel(_manager.Context());
        Assert.Equal("No key", settings.KeyState);

        settings.Key = "synthetic-test-key";
        settings.SetKeyCommand.Execute(null);
        Assert.Equal("Key stored (encrypted)", settings.KeyState);
        Assert.Equal("", settings.Key);

        settings.ClearKeyCommand.Execute(null);
        Assert.Equal("No key", settings.KeyState);
    }

    [Fact]
    public void Key_variable_is_editable_and_checked()
    {
        _manager.WithModels();
        var settings = new ModelSourceSettingsViewModel(_manager.Context());
        Assert.Equal("YADE_API_KEY", settings.KeyVariable);

        settings.KeyVariable = "1BAD-NAME";
        settings.SaveCommand.Execute(null);
        Assert.StartsWith("key variable: expected", settings.Message, StringComparison.Ordinal);
        Assert.Equal("YADE_API_KEY", SetupService.KeyVariable(_manager.Variables["YADE_MODELS"]!));

        settings.KeyVariable = "TEAM_GATEWAY_KEY";
        settings.SaveCommand.Execute(null);
        Assert.Equal("TEAM_GATEWAY_KEY", SetupService.KeyVariable(_manager.Variables["YADE_MODELS"]!));
        Assert.Contains("set it again", settings.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Prices_and_cache_sizes_are_formatted()
    {
        Assert.Equal(new PriceRow("model-a", "0.15", "0.60"), PricesSettingsViewModel.Row(new Yade.Core.Models.ModelInfo("model-a", null, null, new Yade.Core.Models.ModelPrice(0.15m, 0.6m))));
        Assert.Equal("no price", PricesSettingsViewModel.Row(new Yade.Core.Models.ModelInfo("model-b", null, null, null)).Input);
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

        Assert.Equal(new[] { _manager.Variables["YADE_MODELS"] }, _manager.Shell.Opened);
    }

    [Fact]
    public void Settings_offer_the_six_sections()
    {
        Assert.Equal(
            new[] { "Projects", "Model sources and key", "Models and prices", "Automation and posting", "Notifications", "Repository cache", "Assistant", "About and updates" },
            SettingsViewModel.Sections);
    }
}
