using System.Text.RegularExpressions;
using Yaar.Core.Review;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>One Back that leads to the page shown before (change add-back-navigation, decision 133). The origins come from
/// <see cref="NavigationMap"/> and the pages from the templates of <c>MainWindow.xaml</c>, so a new page is tested without a change here.</summary>
public sealed partial class BackNavigationTests : IDisposable
{
    /// <summary>The pages below an entry of the side bar and how to open them; the label is the name Back gives them.</summary>
    private static readonly (string Label, Type Page, Action<MainViewModel> Open)[] _below =
    [
        ("Findings of #42", typeof(FindingQueueViewModel), m => m.OpenQueue([42])),
        ("DEMO-001", typeof(RuleDetailViewModel), m => m.OpenRule("DEMO-001")),
        ("Run review", typeof(RunReviewViewModel), m => m.OpenRunReview(null, start: false)),
    ];

    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    private MainViewModel Main() =>
        new(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.6.0", installed: false), _manager.Shell, () => 0));

    /// <summary>A manager with pull request 42 reviewed, on "To do", without a page before.</summary>
    private async Task<MainViewModel> Reviewed()
    {
        _manager.WithReview();
        var main = Main();
        await main.Picker.Loading;
        await Loaded(main);
        main.OpenRunReview(null, start: true);
        await main.Reviewing;
        main.OpenToDo(); // where the next start begins
        await Loaded(main);
        var fresh = Main();
        await Loaded(fresh);
        return fresh;
    }

    private static Task Loaded(MainViewModel main) => main.Page is BusyViewModel page ? page.Loading : Task.CompletedTask;

    private static async Task<object> Open(MainViewModel main, Action<MainViewModel> open)
    {
        open(main);
        await Loaded(main);
        return main.Page;
    }

    private static async Task Back(MainViewModel main)
    {
        main.BackCommand.Execute(null);
        await Loaded(main);
    }

    private static string Marked(MainViewModel main) => main.Groups.SelectMany(g => g.Items).Single(i => i.IsSelected).Entry.Key;

    [Fact]
    public async Task Back_works_from_every_page_to_every_page()
    {
        var main = await Reviewed();
        var seen = new HashSet<Type>();
        foreach (var entry in NavigationMap.Entries)
        {
            foreach (var (label, type, open) in _below)
            {
                var origin = await Open(main, m => m.Navigate(entry.Key));
                var below = await Open(main, open);
                Assert.True(below.GetType() == type, $"{label} opened from {entry.Label} shows {below.GetType().Name}");
                Assert.Equal("← " + entry.Label, main.BackLabel);

                // From the page below to a page of the side bar and back, then back to where it all started.
                await Open(main, m => m.Navigate(entry.Key));
                Assert.Equal("← " + label, main.BackLabel);
                await Back(main);
                Assert.Same(below, main.Page);
                await Back(main);
                Assert.True(ReferenceEquals(origin, main.Page), $"Back from {label} to {entry.Label} shows another page object");
                Assert.Equal((entry.Key, entry.Area, entry.Key), (main.PageKey, main.Area, Marked(main)));
                if (main.Page is SettingsViewModel settings)
                {
                    Assert.Equal(entry.Label, settings.Section);
                }

                seen.UnionWith([origin.GetType(), below.GetType()]);
            }
        }

        // The page without a project is no entry of its own.
        using var empty = new TestManager();
        var without = new MainViewModel(empty.WithModels().Context(), new UpdateViewModel(new FakeUpdates("0.6.0", installed: false), empty.Shell, () => 0));
        without.Navigate(NavigationMap.Rules);
        seen.Add(without.Page.GetType());

        var window = File.ReadAllText(Path.Join(TestManager.RepositoryRoot(), "src", "Yaar.Manager", "MainWindow.xaml"));
        var pages = PageTemplate().Matches(window).Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(pages);
        var unknown = pages.Except(seen.Select(t => t.Name)).ToList();
        Assert.True(unknown.Count == 0, "MainWindow.xaml has a page this test does not open – add it to NavigationMap or to _below: " + string.Join(", ", unknown));
    }

    [GeneratedRegex("""<DataTemplate DataType="\{x:Type vm:(\w+)\}"><views:""")]
    private static partial Regex PageTemplate();

    [Fact]
    public async Task Findings_lead_back_to_where_they_were_opened()
    {
        var main = await Reviewed();
        Assert.False(main.HasBack);
        Assert.Equal("", main.BackLabel);
        Assert.False(main.BackCommand.CanExecute(null));

        await Open(main, m => m.OpenQueue([42]));
        Assert.Equal(("← To do", "lastrun"), (main.BackLabel, Marked(main)));

        await Open(main, m => m.OpenPullRequests());
        await Open(main, m => m.OpenQueue([42]));
        // Opened from the list the list stays marked (D8).
        Assert.Equal(("← Open pull requests", "prs"), (main.BackLabel, Marked(main)));
        await Back(main);
        Assert.IsType<PullRequestsPageViewModel>(main.Page);
        Assert.Equal("← Findings of #42", main.BackLabel);
        await Back(main);
        Assert.Equal(("← To do", "lastrun"), (main.BackLabel, Marked(main)));
        await Back(main);
        Assert.IsType<ToDoPageViewModel>(main.Page);
        Assert.False(main.HasBack);
    }

    [Fact]
    public async Task Several_steps_lead_back_one_by_one()
    {
        var main = await Reviewed();
        await Open(main, m => m.OpenLastRun());
        await Open(main, m => m.OpenQueue([42]));
        main.Measure(["DEMO-001"]);
        await main.Measuring;

        Assert.Equal(("gym", "← Findings of #42"), (main.PageKey, main.BackLabel));
        await Back(main);
        Assert.IsType<FindingQueueViewModel>(main.Page);
        await Back(main);
        Assert.IsType<LastRunPageViewModel>(main.Page);
    }

    [Fact]
    public async Task Showing_the_same_page_again_is_no_step()
    {
        var main = await Reviewed();
        await Open(main, m => m.OpenPullRequests());
        await Open(main, m => m.OpenPullRequests());
        await Open(main, m => m.OpenSettings("Gym models"));
        await Open(main, m => m.OpenSettings("Notifications"));

        Assert.Equal("← Open pull requests", main.BackLabel);
        await Back(main);
        Assert.Equal("← To do", main.BackLabel);
    }

    [Fact]
    public async Task Only_the_newest_steps_are_kept()
    {
        var main = await Reviewed();
        for (var i = 0; i < PageHistory.Most; i++)
        {
            main.Navigate(i % 2 == 0 ? NavigationMap.Rules : NavigationMap.Gym);
        }

        main.Navigate(NavigationMap.Settings);
        var steps = 0;
        while (main.HasBack)
        {
            await Back(main);
            steps++;
        }

        Assert.Equal(PageHistory.Most, steps);
        Assert.Equal("rules", main.PageKey); // "To do" was the oldest and is gone
    }

    [Fact]
    public async Task Another_project_and_the_end_of_the_setup_forget_the_pages()
    {
        _manager.WithReview();
        _manager.WithProject("other");
        var main = Main();
        main.Navigate(NavigationMap.Rules);
        main.OpenRule("DEMO-001");
        Assert.True(main.HasBack);
        main.Picker.Current = main.Picker.Projects.First(p => !p.Equals(main.Picker.Current));
        Assert.False(main.HasBack);
        Assert.IsType<RulesPageViewModel>(main.Page);

        main.ShowSetup(SetupAssistantViewModel.StepTitles.Count - 1);
        Assert.Equal("← Rules", main.BackLabel);
        await ((SetupAssistantViewModel)main.Page).NextCommand.ExecuteAsync();
        Assert.Equal("todo", main.PageKey);
        Assert.False(main.HasBack);
        await Loaded(main);
    }

    [Fact]
    public async Task A_page_that_is_no_longer_there_is_passed_over()
    {
        _manager.WithReview();
        var context = _manager.Context();
        var main = new MainViewModel(context, new UpdateViewModel(new FakeUpdates("0.6.0", installed: false), _manager.Shell, () => 0));
        main.Navigate(NavigationMap.Rules);
        await Open(main, m => m.Navigate(NavigationMap.NewRules));
        main.Navigate(NavigationMap.Settings);
        Assert.Equal("← New rules", main.BackLabel);

        _manager.Variables.Remove("YAAR_API_KEY");
        context.Access.Refresh();

        Assert.False(main.Access.IsAvailable);
        Assert.Equal("← Rules", main.BackLabel);
        await Back(main);
        Assert.IsType<RulesPageViewModel>(main.Page);
    }

    [Fact]
    public async Task The_list_comes_back_as_it_was_left_with_new_numbers()
    {
        var main = await Reviewed();
        var list = (PullRequestsPageViewModel)await Open(main, m => m.OpenPullRequests());
        list.View = "Needs decision";
        var row = Assert.Single(list.Rows);
        row.IsSelected = true;
        var open = row.Row.Undecided;
        list.Chosen = row; // the table chooses the row whose number is clicked
        main.References.OpenPullRequestCommand.Execute(row.Id);
        await Loaded(main);
        var queue = (FindingQueueViewModel)main.Page;
        queue.DecisionComment = "Synthetic reason.";
        await queue.SkipCommand.ExecuteAsync();

        await Back(main);

        Assert.Same(list, main.Page);
        Assert.Equal("Needs decision", list.View);
        if (open > 1)
        {
            var again = Assert.Single(list.Rows);
            Assert.Equal((open - 1, true), (again.Row.Undecided, again.IsSelected));
            Assert.Same(again, list.Chosen);
        }
        else
        {
            Assert.Empty(list.Rows); // the last finding is decided, so the filter hides the pull request
            list.View = "All open";
            Assert.True(Assert.Single(list.Rows).IsSelected);
        }
    }

    [Fact]
    public async Task Last_run_keeps_the_full_matrix()
    {
        var main = await Reviewed();
        var last = (LastRunPageViewModel)await Open(main, m => m.OpenLastRun());
        last.AllCommand.Execute(null);
        await last.Loading;
        var tab = last.SelectedTab!.Category;

        await Open(main, m => m.OpenQueue([42]));
        await Back(main);

        Assert.Same(last, main.Page);
        Assert.Equal((true, tab), (last.ShowsAll, last.SelectedTab!.Category));
    }

    [Fact]
    public async Task Findings_keep_the_comment_and_show_a_review_made_meanwhile()
    {
        var main = await Reviewed();
        var workflow = main.Session().Workflow;
        var review = workflow.SavedReview(42)!;
        var first = review.Findings[0];
        ReviewStore.Save(workflow.Reviews, review with
        {
            Findings = [first, first with { Number = 2, Line = 90, Message = "Synthetic second finding" }], Groups = null,
        });
        var queue = (FindingQueueViewModel)await Open(main, m => m.OpenQueue([42]));
        queue.Selected = queue.Items.Single(i => i.Item.Finding.Line == 90);
        queue.DecisionComment = "Not finished yet";
        var before = queue.Items.ToList();

        await Open(main, m => m.OpenRule(first.RuleId));
        await Back(main);
        Assert.Equal(before, queue.Items); // nothing was reviewed again, so nothing is read again
        Assert.Equal("Not finished yet", queue.DecisionComment);

        await Open(main, m => m.OpenRule(first.RuleId));
        ReviewStore.Save(workflow.Reviews, review with
        {
            Findings = [first with { Number = 1, Line = 5 }, first with { Number = 2 }, first with { Number = 3, Line = 90, Message = "Synthetic second finding" }], Groups = null,
        });
        await Back(main);
        Assert.Same(queue, main.Page);
        Assert.Equal(3, queue.Items.Count);
        Assert.Equal((90, "Not finished yet"), (queue.Current!.Finding.Line, queue.DecisionComment));
    }

    [Fact]
    public async Task A_rule_keeps_its_tab()
    {
        var main = await Reviewed();
        await Open(main, m => m.OpenQualityReport());
        var rule = (RuleDetailViewModel)await Open(main, m => m.OpenRule("DEMO-001"));
        Assert.Equal("← Quality report", main.BackLabel);
        rule.Tab = "Test cases";

        await Open(main, m => m.Navigate(NavigationMap.Gym));
        await Back(main);

        Assert.Same(rule, main.Page);
        Assert.Equal("Test cases", rule.Tab);
    }
}
