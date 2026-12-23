using Yaar.Application;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>The manager without API key and without GitHub Copilot (change change-model-access-optional, decision 87).</summary>
public sealed class ModelAccessTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    private string ModelsFile => _manager.Variables["YAAR_MODELS"]!;

    private async Task<MainViewModel> Main(ManagerContext? context = null)
    {
        var main = new MainViewModel(context ?? _manager.Context(), new UpdateViewModel(new FakeUpdates("0.5.0", installed: false), _manager.Shell, () => 0));
        await main.Picker.Loading;
        return main;
    }

    private static async Task<T> Open<T>(MainViewModel main, string key)
        where T : BusyViewModel
    {
        main.Navigate(key);
        var page = Assert.IsType<T>(main.Page);
        await page.Loading;
        return page;
    }

    private static NavItemViewModel NewRules(MainViewModel main)
    {
        main.ShowArea(Area.Train);
        return main.Groups.SelectMany(g => g.Items).Single(i => i.Entry.Key == NavigationMap.NewRules);
    }

    [Fact]
    public async Task Assistant_finishes_without_model_access()
    {
        _manager.WithProject("demo", _manager.DemoCopy());
        var main = await Main();
        var setup = Assert.IsType<SetupAssistantViewModel>(main.Page);
        setup.Settings.ModelSource.Source = ModelSourceFormViewModel.NoSource;
        Assert.False(setup.Settings.ModelSource.UsesEndpoint);
        Assert.True(setup.NextCommand.CanExecute(null));

        await setup.NextCommand.ExecuteAsync();

        Assert.Equal((StepState.Done, "None for now"), (setup.Steps[0].State, setup.Steps[0].Text));
        Assert.Equal((StepState.Unknown, ModelCheckViewModel.NeedsAccess), (setup.Steps[1].State, setup.Steps[1].Text));
        Assert.False(setup.Settings.ModelCheck.Access.HasSource);
        while (setup.NextLabel != "Done")
        {
            await setup.NextCommand.ExecuteAsync();
        }

        Assert.False(setup.Settings.GymModels.IsOpen);
        Assert.False(setup.Settings.GymModels.ShowsChoose);
        await setup.NextCommand.ExecuteAsync();

        Assert.IsType<ToDoPageViewModel>(main.Page);
        Assert.Equal((ManagerState.Running, "Ready · 1 project · no model access"), (main.Status.State, main.Status.Text));
        Assert.IsNotType<SetupAssistantViewModel>((await Main()).Page);
    }

    [Fact]
    public async Task Without_access_no_training_button_is_shown_and_hidden_steps_do_not_wait()
    {
        _manager.WithModels().WithProject("demo", _manager.DemoCopy());
        var context = _manager.Context();
        var main = await Main(context);
        Assert.Equal(ModelAccessState.KeyMissing, main.Access.State);

        var rules = await Open<RulesPageViewModel>(main, "rules");
        Assert.Equal(5, rules.Rows.Count);
        Assert.Equal("", rules.Rows.Single(r => r.Row.Id == "DEMO-001").ActionLabel);
        Assert.Equal("", rules.Rows.Single(r => r.Row.Id == "DEMO-002").ActionLabel);
        // A passed measurement is in the rule repository: the release needs no model.
        Assert.Equal("Release", rules.Rows.Single(r => r.Row.Id == "DEMO-003").ActionLabel);
        Assert.True(rules.HasUntested);
        Assert.False(rules.ShowsMeasureUntested);
        Assert.False(rules.MeasureUntestedCommand.CanExecute(null));
        Assert.Equal(rules.Rows.Count(r => r.Row.Waits && r.HasAction), context.Waiting.WaitingRules);

        Assert.False(NewRules(main).IsVisible);
        main.Navigate("newrules");
        Assert.IsType<RulesPageViewModel>(main.Page);

        main.Measure(["DEMO-001"]);
        Assert.IsNotType<GymPageViewModel>(main.Page);
        Assert.Empty(main.GymPage().Measurements);
    }

    [Fact]
    public async Task Buttons_come_back_after_the_key_is_stored_without_a_restart()
    {
        _manager.WithModels().WithProject("demo", _manager.DemoCopy());
        var main = await Main();
        var rules = await Open<RulesPageViewModel>(main, "rules");
        Assert.Equal("", rules.Rows.Single(r => r.Row.Id == "DEMO-001").ActionLabel);

        main.Access.SetUpCommand.Execute(null);
        var settings = Assert.IsType<SettingsViewModel>(main.Page);
        Assert.Equal(SettingsViewModel.ModelSourceSection, settings.Section);
        settings.ModelSource.Key = "synthetic-test-key";
        settings.ModelSource.SaveCommand.Execute(null);

        Assert.True(main.Access.IsAvailable);
        Assert.Equal("Ready · 1 project", main.Status.Text);
        rules = await Open<RulesPageViewModel>(main, "rules");
        Assert.Equal("Measure", rules.Rows.Single(r => r.Row.Id == "DEMO-001").ActionLabel);
        Assert.True(rules.ShowsMeasureUntested);
        Assert.True(NewRules(main).IsVisible);

        settings.ModelSource.ClearKeyCommand.Execute(null);
        Assert.False(main.Access.IsAvailable);
        Assert.False(NewRules(main).IsVisible);
    }

    [Fact]
    public async Task A_failed_call_hides_nothing()
    {
        _manager.WithModels().WithKey().WithProject("demo", _manager.DemoCopy()); // the endpoint answers 503
        var main = await Main();

        main.Measure(["DEMO-001"]);
        await main.Measuring;

        Assert.Equal(MeasurementState.Failed, Assert.Single(main.GymPage().Measurements).State);
        Assert.True(main.Access.IsAvailable);
    }

    [Fact]
    public async Task Without_access_no_review_starts_but_findings_can_be_decided()
    {
        _manager.WithReview();
        var main = await Main();
        main.OpenRunReview(null, start: true);
        await main.Reviewing;
        var waiting = await Open<ToDoPageViewModel>(main, "todo");
        Assert.NotEmpty(waiting.PullRequests);

        SetupService.SetModelSource(ModelsFile, SetupService.NoSource);
        main = await Main();

        var pullRequests = await Open<PullRequestsPageViewModel>(main, "prs");
        Assert.True(main.References.OpenPullRequestCommand.CanExecute(Assert.Single(pullRequests.Rows).Id));
        main.OpenRunReview([42], start: true);
        Assert.Same(pullRequests, main.Page);

        var todo = await Open<ToDoPageViewModel>(main, "todo");
        Assert.DoesNotContain(todo.Rules, r => r.Action is "Measure" or "Improve in OpenCode");
        todo.GoThroughCommand.Execute(null);
        var queue = Assert.IsType<FindingQueueViewModel>(main.Page);
        await queue.Loading;
        await queue.SkipCommand.ExecuteAsync(null);
        Assert.DoesNotContain("not", queue.Message ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Automation_without_access_starts_nothing()
    {
        var azure = _manager.WithReview();
        _manager.Variables.Remove("YAAR_API_KEY");
        var main = await Main();
        await main.Counting; // the numbers and the first page ask Azure DevOps on their own
        await ((main.Page as BusyViewModel)?.Loading ?? Task.CompletedTask);
        var before = azure.Requests.Count;

        await main.Automation.RunAsync("by hand");

        Assert.Equal("Skipped: no model access.", main.Automation.LastSummary);
        Assert.Equal(before, azure.Requests.Count);

        _manager.Variables["YAAR_API_KEY"] = "synthetic-test-key";
        await main.Automation.RunAsync("by hand");
        Assert.Contains("1 reviewed", main.Automation.LastSummary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Copilot_sign_in_is_remembered()
    {
        SetupService.SetModelSource(ModelsFile, ModelSourceFormViewModel.CopilotSource);
        _manager.WithProject("demo", _manager.DemoCopy());
        var main = await Main();
        await main.Access.Asking;
        Assert.Equal((ModelAccessState.SignInMissing, "Not signed in to GitHub Copilot"), (main.Access.State, main.Access.Reason));

        main.Access.SignedIn(true);

        Assert.True(main.Access.IsAvailable);
        Assert.True((await Main()).Access.IsAvailable);
    }

    [Fact]
    public async Task A_sign_in_from_the_command_line_is_found_at_the_next_start()
    {
        SetupService.SetModelSource(ModelsFile, ModelSourceFormViewModel.CopilotSource);
        _manager.WithProject("demo", _manager.DemoCopy());
        var main = await Main();
        await main.Access.Asking;
        Assert.False(main.Access.IsAvailable);

        _manager.SignedInToCopilot = true;
        main = await Main();
        await main.Access.Asking;

        Assert.True(main.Access.IsAvailable);
    }

    [Fact]
    public void A_model_check_of_an_earlier_version_proves_the_sign_in()
    {
        SetupService.SetModelSource(ModelsFile, ModelSourceFormViewModel.CopilotSource);
        var context = _manager.Context();
        Assert.False(context.Access.IsAvailable);

        context.Settings = context.Settings with { LastModelCheck = "GitHub Copilot: 12 models (not probed)" };
        context.Access.Refresh();

        Assert.True(context.Access.IsAvailable);
    }
}
