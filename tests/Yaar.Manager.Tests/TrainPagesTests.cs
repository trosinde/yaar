using Yaar.Application;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Rules page, rule detail, release, gym and OpenCode from the manager (change add-manager-train).</summary>
public sealed class TrainPagesTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    private async Task<MainViewModel> MainOn(string rules)
    {
        _manager.WithProject("demo", rules, rulesBranch: "main");
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.5.0", installed: false), _manager.Shell, () => 0));
        await main.Picker.Loading;
        return main;
    }

    [Fact]
    public async Task New_rules_scan_lists_reviewers_and_a_tick_saves_them_in_yaar_json()
    {
        var azure = _manager.WithReview();
        azure.ReviewThreads = true;
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.5.0", installed: false), _manager.Shell, () => 0));
        await main.Picker.Loading;

        main.Navigate("newrules");
        var page = Assert.IsType<NewRulesPageViewModel>(main.Page);
        await page.Loading;

        Assert.Equal(new[] { "Ben Reviewer", "Zoe Reviewer" }, page.Rows.Select(r => r.Name));
        Assert.DoesNotContain(page.Rows, r => r.Name == "Demo Author");
        page.Rows[1].IsChosen = true;
        var rules = main.Picker.Current!.Rules;
        Assert.Equal("zoe@example.local", Assert.Single(Yaar.Application.DiscoveryService.Chosen(rules)).Id);
        Assert.True(page.FindCommand.CanExecute(null));

        page.Filter = "ben";
        Assert.Equal("Ben Reviewer", Assert.Single(page.Rows).Name);
        page.Filter = "";
        page.Months = 3;
        await page.Loading;
        Assert.True(page.Rows.Single(r => r.Name == "Zoe Reviewer").IsChosen);
    }

    [Fact]
    public async Task New_rules_find_candidates_without_opencode_and_measure_the_draft()
    {
        var azure = _manager.WithReview();
        azure.ReviewThreads = true;
        _manager.Variables[DiscoveryService.FolderVariable] = Path.Join(_manager.Root, "discovery");
        var models = new FakeEndpoint(Analysis);
        _manager.Endpoint = new Routing(models, azure);
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.5.0", installed: false), _manager.Shell, () => 0));
        await main.Picker.Loading;
        var navigator = new MeasureRecorder();
        var page = new NewRulesPageViewModel(_manager.Context(), main.Picker.Current!, navigator: navigator);
        await page.Loading;
        foreach (var row in page.Rows)
        {
            row.IsChosen = true;
        }

        Assert.Equal("Find candidates", page.FindLabel);
        await page.FindHereCommand.ExecuteAsync(null);

        Assert.True(page.HasPending);
        Assert.StartsWith("Read 2 review comments with gpt-4.1-mini? At most", page.PendingText, StringComparison.Ordinal);
        Assert.Equal(0, models.Calls);

        await page.StartCommand.ExecuteAsync(null);

        Assert.False(page.HasPending);
        Assert.Equal(2, models.Calls);
        var single = Assert.Single(page.Singles);
        Assert.Equal("Log caught exceptions", single.Title);
        Assert.Equal("2 in 1 PRs", single.Comments);
        Assert.False(single.IsChosen);
        Assert.False(page.CreateCommand.CanExecute(null));
        single.IsChosen = true;
        Assert.Equal("Create 1 draft and measure", page.CreateLabel);

        await page.CreateCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "DEMO-006" }, navigator.Measured);
        Assert.False(page.HasCandidates);
        Assert.StartsWith("Drafts written: DEMO-006.", page.Message, StringComparison.Ordinal);
        Assert.Contains(Yaar.Core.RuleLoader.Load(main.Picker.Current!.Rules).Rules, r => r.Id == "DEMO-006" && r.Status == Yaar.Core.RuleStatus.Draft);
    }

    /// <summary>The fake model of the analysis: reads both comments as one problem, groups them, writes the draft.</summary>
    private static string Analysis(string user) =>
        user.StartsWith("Rules that exist:", StringComparison.Ordinal)
            ? """{"comments":[{"index":0,"kind":"problem","problem":"A caught exception is not logged.","category":"code","level":"L2","rule":null},{"index":1,"kind":"problem","problem":"An empty catch block hides the exception.","category":"code","level":"L2","rule":null}]}"""
        : user.Contains("\nProblems:", StringComparison.Ordinal)
            ? """{"candidates":[{"title":"Log caught exceptions","problem":"A caught exception must be logged.","comments":[0,1]}]}"""
        : user.Contains("\nCandidate:", StringComparison.Ordinal)
            ? """{"title":"Log caught exceptions","objective":"A caught exception must be logged.","instructions":["Check catch blocks."],"pass":["Every catch block logs."],"fail":["A catch block neither logs nor rethrows."],"appliesTo":["**/*.cs"],"level":"L2","severity":"major","bad":{"file":"src/Example/Job.cs","line":4,"code":"class Job\n{\n    void Run() { try { Work(); } catch { } }\n}\n"},"good":{"file":"src/Example/Job.cs","code":"class Job\n{\n    void Run() { try { Work(); } catch (Exception ex) { Log(ex); } }\n}\n"}}"""
        : FakeEndpoint.NoFindings;

    /// <summary>Records which rules the page sends to the gym.</summary>
    private sealed class MeasureRecorder : ITrainNavigator
    {
        public List<string> Measured { get; } = [];

        public void OpenRule(string ruleId, bool release = false)
        {
        }

        public void OpenRules()
        {
        }

        public void Measure(IReadOnlyList<string> ruleIds) => Measured.AddRange(ruleIds);
    }

    [Fact]
    public async Task Gym_page_chooses_gym_models_and_default_model()
    {
        _manager.WithEndpoint(FakeEndpoint.Correct());
        var rules = _manager.DemoCopy();
        RuleConfigFile.WriteGymModels(rules, ["model-a", "gone-model"]);
        var main = await MainOn(rules);
        main.Navigate("gym");
        var page = Assert.IsType<GymPageViewModel>(main.Page);
        await page.Loading;
        var models = page.ModelSettings;
        Assert.Equal("Gym models (2): model-a · gone-model", models.GymText);
        Assert.StartsWith("Default model: ", models.DefaultText, StringComparison.Ordinal);

        await models.OpenCommand.ExecuteAsync(null);

        Assert.True(models.IsOpen);
        Assert.Equal(new[] { "gone-model", "model-a" }, models.Choices.Where(c => c.IsSelected).Select(c => c.Model).Order(StringComparer.Ordinal));
        Assert.StartsWith("2 of 5 models chosen", models.ChosenText, StringComparison.Ordinal);

        foreach (var choice in models.Choices)
        {
            choice.IsSelected = false;
        }

        Assert.False(models.SaveCommand.CanExecute(null));
        models.Choices.Single(c => c.Model == "model-b").IsSelected = true;
        models.DefaultModel = "model-b";
        await models.SaveCommand.ExecuteAsync(null);
        await page.Loading;

        Assert.False(models.IsOpen);
        Assert.StartsWith("Saved in yaar.json and committed (", models.Message, StringComparison.Ordinal);
        Assert.Equal("Gym models (1): model-b", models.GymText);
        Assert.Equal("Default model: model-b", models.DefaultText);
        var saved = RuleConfigFile.Settings(rules);
        Assert.Equal("model-b", Assert.Single(saved.GymModels));
        Assert.Equal("model-b", saved.DefaultModel);

        // The same choice in the settings, without opening a project form.
        main.OpenSettings("Gym models");
        var settings = ((SettingsViewModel)main.Page).GymModels;
        Assert.Equal("Gym models (1): model-b", settings.GymText);
        await settings.OpenCommand.ExecuteAsync(null);
        settings.Choices.Single(c => c.Model == "model-a").IsSelected = true;
        await settings.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Gym models (2): model-a · model-b", settings.GymText);
        main.Navigate("gym");
        await page.Loading;
        Assert.Equal("Gym models (2): model-a · model-b", page.ModelSettings.GymText);
    }

    [Fact]
    public async Task Rules_page_lists_the_demo_rules_with_one_next_step_each()
    {
        _manager.WithModels().WithKey();
        var main = await MainOn(_manager.DemoCopy());
        main.Navigate("rules");
        var page = Assert.IsType<RulesPageViewModel>(main.Page);
        await page.Loading;

        Assert.Equal(5, page.Rows.Count);
        Assert.Equal("Measure", page.Rows.Single(r => r.Row.Id == "DEMO-001").ActionLabel);
        Assert.Equal("Add cases in OpenCode", page.Rows.Single(r => r.Row.Id == "DEMO-002").ActionLabel);
        Assert.Equal("Release", page.Rows.Single(r => r.Row.Id == "DEMO-003").ActionLabel);
        Assert.False(page.Rows.Single(r => r.Row.Id == "DEMO-004").HasAction);
        Assert.StartsWith("rules on main · ", page.State, StringComparison.Ordinal);
        Assert.EndsWith("0 errors", page.State, StringComparison.Ordinal);
        Assert.Equal("Measure untested (1)", page.MeasureUntestedLabel);

        page.View = "Next step open";
        Assert.Equal(new[] { "DEMO-001", "DEMO-002", "DEMO-003" }, page.Rows.Select(r => r.Row.Id).Order(StringComparer.Ordinal));
        page.View = "All";
        page.Status = "released";
        Assert.Equal("DEMO-004", Assert.Single(page.Rows).Row.Id);

        // A drop-down loses its choice when its entry leaves the list, even for a moment: a refresh must not touch it.
        var changes = 0;
        page.Statuses.CollectionChanged += (_, _) => changes++;
        page.Reload();
        await page.Loading;
        Assert.Equal(0, changes);
        Assert.Equal("released", page.Status);
        Assert.Equal(new[] { "All", "deprecated", "draft", "observe", "released" }, page.Statuses);
        Assert.Equal("DEMO-004", Assert.Single(page.Rows).Row.Id);
    }

    [Fact]
    public async Task Publish_wiki_asks_first_and_reports_a_push_that_fails()
    {
        _manager.WithModels();
        var rules = _manager.DemoCopy();
        var main = await MainOn(rules);
        main.Navigate("rules");
        var page = (RulesPageViewModel)main.Page;
        await page.Loading;

        _manager.Shell.Answer = false;
        await page.PublishWikiCommand.ExecuteAsync(null);
        Assert.StartsWith("Write the examples and wiki pages of demo, commit", Assert.Single(_manager.Shell.Questions), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Join(rules, "wiki")));

        _manager.Shell.Answer = true;
        await page.PublishWikiCommand.ExecuteAsync(null);
        Assert.StartsWith("Wiki not published: push of 'main' refused", page.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(rules, "wiki", "README.md")));
    }

    [Fact]
    public async Task Add_cases_opens_opencode_in_the_rule_folder_with_the_prompt_on_the_clipboard()
    {
        _manager.WithModels().WithKey();
        var rules = _manager.DemoCopy();
        var main = await MainOn(rules);
        main.Navigate("rules");
        var page = (RulesPageViewModel)main.Page;
        await page.Loading;
        var demo002 = page.Rows.Single(r => r.Row.Id == "DEMO-002");

        await page.ActionCommand.ExecuteAsync(demo002);
        Assert.Equal("OpenCode not found – Settings › OpenCode has the download link and a field for its path.", page.Message);
        Assert.Empty(_manager.Shell.Copied);

        _manager.InstalledPrograms.Add("OpenCode 1.2.3");
        await page.ActionCommand.ExecuteAsync(demo002);
        Assert.Equal(new[] { "opencode://new-session?directory=" + Uri.EscapeDataString(rules) + "&prompt=" + Uri.EscapeDataString(AssistantService.AddCasesPrompt("DEMO-002", "demo")) }, _manager.Shell.Opened);
        Assert.Equal(AssistantService.AddCasesPrompt("DEMO-002", "demo"), Assert.Single(_manager.Shell.Copied));
    }

    [Fact]
    public async Task Rule_detail_shows_ladder_cases_history_and_offers_the_next_release()
    {
        _manager.WithModels();
        var main = await MainOn(_manager.DemoCopy());

        main.OpenRule("DEMO-001");
        var detail = Assert.IsType<RuleDetailViewModel>(main.Page);
        await detail.Loading;

        Assert.Equal("No silent catch", detail.Title);
        Assert.Equal(new[] { "draft" }, detail.Ladder.Where(s => s.Reached).Select(s => s.Name));
        Assert.Equal("Release as observe", detail.ReleaseLabel);
        Assert.Equal(3, detail.Cases.Count);
        Assert.Equal("demo rules", Assert.Single(detail.History).Subject);
        Assert.Empty(detail.Measurements);
        Assert.Contains(detail.Sections, s => s.Heading.Length > 0);

        detail.OpenRelease();
        Assert.NotNull(detail.Release);
        Assert.Null(detail.Release!.Model);
        Assert.False(detail.Release.ReleaseCommand.CanExecute(null));
        Assert.StartsWith("No model passed gate 1", detail.Release.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Demote_asks_and_commits_observe_without_a_measurement()
    {
        _manager.WithModels();
        var rules = _manager.DemoCopy();
        var main = await MainOn(rules);
        main.OpenRule("DEMO-004");
        var detail = (RuleDetailViewModel)main.Page;
        await detail.Loading;
        Assert.True(detail.DemoteCommand.CanExecute(null));

        await detail.DemoteCommand.ExecuteAsync(null);
        await detail.Loading;

        Assert.StartsWith("Demote DEMO-004 to observe?", _manager.Shell.Questions[^1], StringComparison.Ordinal);
        Assert.Equal("observe", detail.Status + (detail.Status == "observe" ? "" : " · " + detail.Message));
        Assert.Equal(2, detail.History.Count);
    }

    [Fact]
    public async Task Measurement_with_live_boxes_ends_passed_and_releases_as_observe()
    {
        _manager.WithEndpoint(FakeEndpoint.Correct());
        var rules = _manager.DemoCopy();
        var main = await MainOn(rules);

        main.Measure(["DEMO-001"]);
        await main.Measuring;

        var gym = Assert.IsType<GymPageViewModel>(main.Page);
        var measurement = Assert.Single(gym.Measurements);
        Assert.Equal(MeasurementState.Passed, measurement.State);
        Assert.NotNull(measurement.Proposal);
        Assert.Contains(measurement.Models, m => m.Cells.All(c => c.Summary == "5 of 5" && c.Runs.All(r => r.State == RunState.Hit)));
        Assert.True(measurement.ReleaseCommand.CanExecute(null));
        Assert.False(measurement.ImproveCommand.CanExecute(null));
        Assert.NotEmpty(Directory.GetFiles(Path.Join(rules, "evaluation", "results"), "*.json", SearchOption.AllDirectories));

        measurement.ReleaseCommand.Execute(null);
        var detail = Assert.IsType<RuleDetailViewModel>(main.Page);
        await detail.Loading;
        for (var i = 0; i < 50 && detail.Release is null; i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        var release = detail.Release!;
        Assert.Equal(measurement.Proposal, release.Model);
        await release.ReleaseCommand.ExecuteAsync(null);
        await detail.Loading;

        Assert.Null(release.Problem);
        Assert.Equal("observe", detail.Status);
    }

    [Fact]
    public async Task Measurement_without_a_passing_model_offers_improve()
    {
        _manager.WithEndpoint(FakeEndpoint.Blind());
        var main = await MainOn(_manager.DemoCopy());

        main.Measure(["DEMO-001"]);
        await main.Measuring;

        var measurement = Assert.Single(((GymPageViewModel)main.Page).Measurements);
        Assert.Equal(MeasurementState.NoModelPassed, measurement.State);
        Assert.Equal("No model passed gate 1", measurement.Ending);

        // A case that ran and missed must not look like one that never ran (owner test 19.12.2026).
        Assert.All(measurement.Models, m =>
        {
            Assert.Equal("0 of 5", m.Cells[0].Summary);
            Assert.All(m.Cells[0].Runs, r => Assert.Equal(RunState.Miss, r.State));
            Assert.All(m.Cells.Skip(1), c =>
            {
                Assert.Equal("skipped, gate 1 failed", c.Summary);
                Assert.All(c.Runs, r => Assert.Equal(RunState.Skipped, r.State));
            });
        });
        Assert.True(measurement.ImproveCommand.CanExecute(null));
        Assert.False(measurement.ReleaseCommand.CanExecute(null));
    }

    [Fact]
    public void Runs_that_did_not_reach_the_model_are_not_counted()
    {
        var cell = new CaseCell("bad: sample", 5);
        Assert.Equal("", cell.Summary);

        cell.Set(1, RunState.Hit);
        cell.Set(2, RunState.Miss);
        Assert.Equal("1 of 2", cell.Summary);

        cell.Set(3, RunState.NotReached);
        cell.Skip("stopped");

        Assert.Equal("1 of 2 · 1 not reached", cell.Summary);
        Assert.Equal([RunState.Hit, RunState.Miss, RunState.NotReached, RunState.Skipped, RunState.Skipped], cell.Runs.Select(r => r.State));
    }

    [Fact]
    public async Task Stopped_measurement_saves_nothing()
    {
        var endpoint = FakeEndpoint.Correct();
        _manager.WithEndpoint(endpoint);
        var rules = _manager.DemoCopy();
        var main = await MainOn(rules);
        var gym = main.GymPage();
        using var measurement = new MeasurementViewModel(_manager.Context(), main.Picker.Current!, "DEMO-001", main);

        measurement.Stop();
        await measurement.RunAsync();

        Assert.Equal(MeasurementState.Stopped, measurement.State);
        Assert.Equal(0, endpoint.Calls);
        Assert.False(Directory.Exists(Path.Join(rules, "evaluation", "results")));
        Assert.True(measurement.AgainCommand.CanExecute(null));
        Assert.NotNull(gym);
    }

    [Fact]
    public void Measure_untested_asks_once_with_rules_and_calls()
    {
        Assert.Equal("Measure 3 rules (DEMO-001, DEMO-005, DEMO-006) with up to 60 model calls?",
            GymPageViewModel.UntestedQuestion([new("DEMO-001", "a", 30), new("DEMO-005", "b", 20), new("DEMO-006", "c", 10)]));
        Assert.Equal("1 of these rules was measured with an older prompt of YAAR.\n\nMeasure 2 rules (DEMO-001, DEMO-005) with up to 50 model calls?",
            GymPageViewModel.UntestedQuestion([new("DEMO-001", "a", 30, Again: true), new("DEMO-005", "b", 20)]));
    }

    [Fact]
    public async Task Exit_asks_only_while_jobs_run()
    {
        _manager.WithModels();
        var main = await MainOn(_manager.DemoCopy());

        Assert.True(main.ConfirmExit());
        Assert.Empty(_manager.Shell.Questions);
    }
}
