using Yaar.Application;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Navigation, areas, project picker, search, jobs and status (tasks 3.1–3.4, 5.1).</summary>
public sealed class ShellTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    private MainViewModel Main() =>
        new(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.4.0", installed: false), _manager.Shell, () => 0));

    [Fact]
    public void Activity_bar_shows_the_areas_of_the_design_in_order()
    {
        _manager.WithModels().WithProject("app");
        var main = Main();

        Assert.Equal(new[] { "To do", "Review", "Train", "Reporting" }, main.MainAreas.Select(a => a.Label));
        Assert.Equal("Settings", main.SettingsArea.Label);
        // To do | Review, Train | Reporting: a line parts the blocks.
        Assert.Equal(new[] { "Review", "Reporting" }, main.MainAreas.Where(a => a.LineAbove).Select(a => a.Label));
        Assert.Equal(Area.ToDo, main.Area);
        Assert.Equal("To do", Assert.Single(main.Areas, a => a.IsSelected).Label);
    }

    [Theory]
    [InlineData(Area.ToDo, false, "To do")]
    [InlineData(Area.Review, true, "Open pull requests, Last run")]
    [InlineData(Area.Train, true, "Rules, Gym, New rules")]
    [InlineData(Area.Reporting, true, "Quality report, Rule effectiveness, Review coverage, Costs, Performance")]
    public void Side_bar_shows_only_the_pages_of_the_area(Area area, bool sideBar, string pages)
    {
        _manager.WithModels().WithProject("app");
        var main = Main();

        main.ShowArea(area);

        Assert.Equal(sideBar, main.HasSideBar);
        Assert.Equal(pages, string.Join(", ", main.Groups.SelectMany(g => g.Items).Select(i => i.Label)));
        Assert.Equal(area, Assert.Single(main.Areas, a => a.IsSelected).Area);
        Assert.Equal(main.Groups[0].Items[0].Entry.Key, main.PageKey);
    }

    [Fact]
    public async Task Numbers_of_the_navigation_come_from_what_the_pages_read()
    {
        _manager.WithModels().WithKey().WithProject("app").WithProject("web");
        var context = _manager.Context();
        var main = new MainViewModel(context, new UpdateViewModel(new FakeUpdates("0.4.0", installed: false), _manager.Shell, () => 0));
        main.Picker.Current = main.Picker.Projects.Single(p => p.Name == "app");
        AreaItemViewModel Item(Area area) => main.Areas.Single(a => a.Area == area);
        string Note(string key) => main.Groups.SelectMany(g => g.Items).Single(i => i.Entry.Key == key).Note;
        await ((BusyViewModel)main.Page).Loading;
        main.ShowArea(Area.Train);
        await ((BusyViewModel)main.Page).Loading;

        context.Waiting.Take("app", [Rule("A-1", RuleAction.Measure), Rule("A-2", RuleAction.None), Rule("A-3", RuleAction.AddCases), Rule("A-4", RuleAction.Improve)]);
        Assert.Equal((2, "2", "Train, 2 waiting"), (Item(Area.Train).Count, Item(Area.Train).CountText, Item(Area.Train).AutomationName));
        Assert.Equal("4", Note("rules"));
        Assert.Equal("", Note("gym"));

        // A page of another project that answers late changes nothing.
        context.Waiting.Take("web", [Rule("W-1", RuleAction.Measure)]);
        Assert.Equal("4", Note("rules"));

        context.Waiting.Reset("web");
        Assert.Equal((0, "", "Train"), (Item(Area.Train).Count, Item(Area.Train).CountText, Item(Area.Train).AutomationName));
        Assert.Equal((0, 0), (Item(Area.Reporting).Count, Item(Area.Settings).Count));
    }

    private static RuleRow Rule(string id, RuleAction action) =>
        new(id, "Synthetic rule", "code", "draft", false, "L2", "major", 1, 1, null, null, null, "") { Action = action };

    [Fact]
    public void Settings_are_an_area_with_the_setup_assistant_on_top()
    {
        _manager.WithModels().WithProject("app");
        var main = Main();

        main.ShowArea(Area.Settings);

        Assert.Equal(
            new[]
            {
                "(none): Setup assistant", "Setup: Model source, Models, Project, Gym models, OpenCode, Shared results, AI assistants",
                "Automation: Automation and posting, Notifications", "This computer: Repository cache, Export and import, About and updates",
            },
            main.Groups.Select(g => $"{g.Title ?? "(none)"}: {string.Join(", ", g.Items.Select(i => i.Label))}"));
        Assert.Equal(SettingsViewModel.Sections, main.Groups.Skip(1).SelectMany(g => g.Items).Select(i => i.Label));
        Assert.Equal("Model source", Assert.IsType<SettingsViewModel>(main.Page).Section);
        var items = main.Groups.SelectMany(g => g.Items).ToDictionary(i => i.Label, i => i.Step);
        Assert.Equal((StepState.Missing, "No API key yet"), (items["Model source"]!.State, items["Model source"]!.Text));
        Assert.Equal(StepState.Done, items["Project"]!.State);
        Assert.Null(items["Notifications"]);

        main.OpenSettings("Gym models");
        Assert.Equal("Gym models", ((SettingsViewModel)main.Page).Section);
        Assert.Equal("Gym models", Assert.Single(main.Groups.SelectMany(g => g.Items), i => i.IsSelected).Label);

        main.Navigate("setup");
        Assert.IsType<SetupAssistantViewModel>(main.Page);
        Assert.True(main.IsSettings);
        main.ShowArea(Area.ToDo);
        Assert.Equal("todo", main.PageKey);
        Assert.Equal("todo", Main().PageKey);
    }

    [Fact]
    public void Reporting_area_shows_only_the_reports()
    {
        _manager.WithModels().WithProject("app");
        var main = Main();

        main.ShowArea(Area.Reporting);

        Assert.Equal(new[] { "Quality report", "Rule effectiveness", "Review coverage", "Costs", "Performance" }, main.Groups.SelectMany(g => g.Items).Select(i => i.Label));
        Assert.Equal("report", main.PageKey);
    }

    [Fact]
    public async Task New_rules_page_scans_by_itself_and_stays_usable_without_azure_devops()
    {
        _manager.WithModels().WithKey().WithProject("app");
        var main = Main();

        main.Navigate("newrules");

        var page = Assert.IsType<NewRulesPageViewModel>(main.Page);
        await page.Loading;
        Assert.StartsWith("Pull requests not readable", page.ScanText, StringComparison.Ordinal);
        Assert.Empty(page.Rows);
        Assert.False(page.FindCommand.CanExecute(null));
        Assert.Single(main.Groups.SelectMany(g => g.Items), i => i.IsSelected);
    }

    [Fact]
    public void Each_area_remembers_its_last_page_also_after_a_restart()
    {
        _manager.WithModels().WithProject("app");
        var main = Main();
        main.Navigate("gym");
        main.ShowArea(Area.Reporting);
        main.Navigate("coverage");
        main.Navigate("lastrun");

        main.ShowArea(Area.Train);
        Assert.Equal("gym", main.PageKey);

        // The manager starts on the last page of To do, Review or Train; reports are never the start.
        var again = Main();
        Assert.Equal("gym", again.PageKey);
        again.ShowArea(Area.Review);
        Assert.Equal("lastrun", again.PageKey);
        again.ShowArea(Area.Reporting);
        Assert.Equal("coverage", again.PageKey);
        Assert.Equal("lastrun", Main().PageKey);
    }

    [Fact]
    public void Last_page_of_an_older_manager_json_still_counts()
    {
        _manager.WithModels().WithProject("app");
        var context = _manager.Context();
        File.WriteAllText(context.SettingsFile, """{ "LastProject": "app", "LastWorkPage": "gym" }""");

        var main = Main();

        Assert.Equal("gym", main.PageKey);
        main.ShowArea(Area.Review);
        Assert.Equal("prs", main.PageKey);
        main.ShowArea(Area.Train);
        Assert.Equal("gym", main.PageKey);
    }

    [Fact]
    public void Setup_assistant_opens_without_model_source_or_project()
    {
        Assert.IsType<SetupAssistantViewModel>(Main().Page);

        _manager.WithModels();
        Assert.IsType<SetupAssistantViewModel>(Main().Page);

        _manager.WithProject("app");
        Assert.IsType<ToDoPageViewModel>(Main().Page);
    }

    [Fact]
    public void Picker_keeps_the_last_project_across_starts()
    {
        _manager.WithModels().WithProject("app").WithProject("web");
        var main = Main();
        main.Picker.Current = main.Picker.Projects.Single(p => p.Name == "web");

        Assert.Equal("web", Main().Picker.Current?.Name);
    }

    [Fact]
    public async Task Picker_names_a_wrong_rule_branch_and_copies_the_command_without_switching()
    {
        var folder = _manager.GitFolder("feature");
        _manager.WithModels().WithProject("app", folder, rulesBranch: "main");

        var picker = Main().Picker;
        await picker.Loading;

        Assert.Equal("Rule folder is on 'feature', project expects 'main': git checkout main", picker.BranchProblem);
        picker.CopyCommand.Execute(null);
        Assert.Equal(new[] { "git checkout main" }, _manager.Shell.Copied);
        Assert.Contains("feature", File.ReadAllText(Path.Join(folder, ".git", "HEAD")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Picker_shows_no_problem_on_the_right_branch()
    {
        var folder = _manager.GitFolder("main");
        _manager.WithModels().WithProject("app", folder, rulesBranch: "main");
        var picker = Main().Picker;
        await picker.Loading;

        Assert.Null(picker.BranchProblem);
    }

    [Fact]
    public async Task Search_finds_rules_by_id_and_title_words_and_projects_by_name()
    {
        _manager.WithModels().WithProject("app").WithProject("web");
        var main = Main();
        main.Picker.Current = main.Picker.Projects.Single(p => p.Name == "app");
        await main.Search.Loading;

        main.Search.Query = "demo-001";
        Assert.Equal("Rule", Assert.Single(main.Search.Hits).Kind);

        main.Search.Query = "silent catch";
        Assert.Contains(main.Search.Hits, h => h.Rule?.Title == "No silent catch");

        main.Search.Query = "web";
        Assert.Contains(main.Search.Hits, h => h.Project?.Name == "web");
    }

    [Fact]
    public async Task Search_opens_a_rule_on_the_rules_page_and_a_project_in_the_picker()
    {
        _manager.WithModels().WithProject("app").WithProject("web");
        var main = Main();
        main.Picker.Current = main.Picker.Projects.Single(p => p.Name == "app");
        await main.Search.Loading;

        main.Search.Query = "DEMO-001";
        main.Search.OpenCommand.Execute(null);
        var page = Assert.IsType<RuleDetailViewModel>(main.Page);
        await page.Loading;
        Assert.Equal("DEMO-001", page.RuleId);
        Assert.Equal("No silent catch", page.Title);
        Assert.Equal("rules", main.PageKey);
        Assert.Equal("", main.Search.Query);

        main.Search.Query = "web";
        main.Search.OpenCommand.Execute(main.Search.Hits.Single(h => h.Project is not null));
        Assert.Equal("web", main.Picker.Current?.Name);
    }

    [Fact]
    public async Task Jobs_report_progress_and_failure_and_count_running_ones()
    {
        var jobs = _manager.Context().Jobs;

        var result = await jobs.Run("ok", (progress, _) =>
        {
            progress.Report("half");
            return 42;
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => jobs.Run<int>("bad", (_, _) => throw new InvalidOperationException("broken")));

        Assert.Equal(42, result);
        Assert.Equal("done", jobs.Jobs[0].Status);
        Assert.Equal("failed", jobs.Jobs[1].Status);
        Assert.Equal("broken", jobs.Jobs[1].Error);
        Assert.Equal(0, jobs.Running);
        jobs.ClearDone();
        Assert.Empty(jobs.Jobs);
    }

    [Fact]
    public void Status_is_error_without_model_source_or_project_and_running_otherwise()
    {
        var none = ManagerStatus.Compute(new ModelSource(1, false, null), 0);
        var noProject = ManagerStatus.Compute(new ModelSource(1, true, null), 0);
        var ready = ManagerStatus.Compute(new ModelSource(1, true, null), 2);

        Assert.Equal((ManagerState.Error, "YAAR – No model source set up"), (none.State, none.Tooltip));
        Assert.Equal(ManagerState.Error, noProject.State);
        Assert.Equal((ManagerState.Running, "YAAR – Ready · 2 projects"), (ready.State, ready.Tooltip));
    }

    [Fact]
    public void Tooltip_is_at_most_63_characters()
    {
        Assert.Equal(63, new ManagerStatus(ManagerState.Attention, new string('x', 100)).Tooltip.Length);
    }
}
