using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Core.Review;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>To do, open pull requests, run review, last run and the finding queue (change add-manager-review), end to end
/// with a local git repository, a fake Azure DevOps and fake models.</summary>
public sealed class ReviewPagesTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    private async Task<(MainViewModel Main, FakeAzure Azure)> Reviewed()
    {
        var azure = _manager.WithReview();
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.6.0", installed: false), _manager.Shell, () => 0));
        await main.Picker.Loading;
        await ((BusyViewModel)main.Page).Loading;
        main.OpenRunReview(null, start: true);
        await main.Reviewing;
        return (main, azure);
    }

    [Fact]
    public async Task Run_review_now_reviews_with_the_last_filters_and_skips_unchanged_the_second_time()
    {
        var (main, _) = await Reviewed();
        var run = Assert.IsType<RunReviewViewModel>(main.Page);
        var line = Assert.Single(run.Lines);
        Assert.False(line.Failed, line.Result);
        Assert.False(line.Skipped);
        Assert.EndsWith("Nothing was posted.", run.Result, StringComparison.Ordinal);
        var job = main.Jobs.Jobs.First(j => j.Name == "Review #42");
        Assert.Matches(@"^#42 · \d+ of \d+ rules$", job.Step);
        Assert.True(job.CanStop);
        Assert.Equal(1d, job.Fraction);
        Assert.Equal(1d, run.Fraction);
        Assert.Null(run.Step);

        main.OpenRunReview(null, start: true);
        await main.Reviewing;
        var again = (RunReviewViewModel)main.Page;
        Assert.True(Assert.Single(again.Lines).Skipped);
        Assert.Contains("observe + released", main.Session().LastFilter.Status, StringComparison.Ordinal);
    }

    /// <summary>The saved review of pull request 42 with a group of four places – three of DEMO-001, one of DEMO-003 – and one finding
    /// alone (change add-finding-groups); synthetic.</summary>
    private static void SaveGroup(MainViewModel main, bool grouped = true)
    {
        var workflow = main.Session().Workflow;
        var saved = workflow.SavedReview(42)!;
        ReviewFinding Finding(int number, int line, string rule) =>
            new(number, rule, "Title of " + rule, "L2", Severity.Major, RuleStatus.Released, "src/Demo/OrderWorker.cs", line, "Message " + number, null);
        ReviewStore.Save(workflow.Reviews, saved with
        {
            Findings = [Finding(1, 1, "DEMO-001"), Finding(2, 6, "DEMO-001"), Finding(3, 11, "DEMO-001"), Finding(4, 14, "DEMO-003"), Finding(5, 16, "DEMO-004")],
            Groups = grouped ? [new([1, 2, 3, 4], "One cause", true)] : null,
            Grouping = null,
        });
    }

    private static async Task<FindingQueueViewModel> Queue(MainViewModel main)
    {
        main.OpenQueue([42]);
        var queue = Assert.IsType<FindingQueueViewModel>(main.Page);
        await queue.Loading;
        await queue.Linking;
        return queue;
    }

    [Fact]
    public async Task Group_is_one_entry_and_wrong_leaves_the_other_rule_open()
    {
        var (main, _) = await Reviewed();
        SaveGroup(main);
        main.OpenToDo();
        await ((ToDoPageViewModel)main.Page).Loading;
        Assert.Equal("Go through 2 findings", ((ToDoPageViewModel)main.Page).GoThroughLabel);

        var queue = await Queue(main);
        Assert.Equal("1 of 2", queue.Position);
        Assert.Equal("OrderWorker.cs:1 · 4 places", queue.Items[0].Location);
        Assert.Equal(("One cause, 4 places – decided and posted as one", "One cause"), (queue.GroupTitle, queue.Cause));
        Assert.Equal(new[] { "src/Demo/OrderWorker.cs:6", "src/Demo/OrderWorker.cs:11", "src/Demo/OrderWorker.cs:14" }, queue.Places.Select(p => p.Place));
        Assert.Equal("Also violates DEMO-003 Title of DEMO-003. Wrong counts for DEMO-001 only.", queue.OtherRules);

        queue.DecisionComment = "Generated code";
        await queue.WrongCommand.ExecuteAsync(null);
        await queue.Publishing;

        Assert.Equal(new[] { "wrong", "open", "open" }, queue.Items.Select(i => i.Decision));
        Assert.Equal(("DEMO-003", "OrderWorker.cs:14"), (queue.Items[2].Rule, queue.Items[2].Location));
        Assert.Equal(2, main.Areas.Single(a => a.Area == Area.Review).Count);
        Assert.Equal(new[] { 1, 4, 5 }, (await Queue(main)).Items.Select(i => i.Item.Finding.Number).Order());
    }

    [Fact]
    public async Task One_place_is_decided_alone_and_the_group_keeps_the_others()
    {
        var (main, azure) = await Reviewed();
        SaveGroup(main);
        var queue = await Queue(main);

        queue.AloneCommand.Execute(queue.Places[1]);

        Assert.Equal("src/Demo/OrderWorker.cs:11", queue.Location);
        Assert.Null(queue.GroupTitle);
        Assert.Equal("OrderWorker.cs:1 · 3 places", queue.Items[0].Location);
        await queue.SkipCommand.ExecuteAsync(null);
        queue.Selected = queue.Items[0];
        await queue.PostCommand.ExecuteAsync(null);

        Assert.Single(azure.Requests, r => r.Method == HttpMethod.Post && r.Path.EndsWith("/threads", StringComparison.Ordinal));
        var again = await Queue(main);
        Assert.Equal(new[] { "posted", "open", "skipped" }, again.Items.OrderBy(i => i.Item.Finding.Number == 3 ? 9 : i.Item.Finding.Number).Select(i => i.Decision.Split(' ')[0]));
    }

    [Fact]
    public async Task Last_run_groups_reviews_afterwards_once_after_the_question()
    {
        var (main, _) = await Reviewed();
        SaveGroup(main, grouped: false);
        main.OpenLastRun();
        var page = Assert.IsType<LastRunPageViewModel>(main.Page);
        await page.Loading;
        Assert.True(page.CanGroup);

        _manager.Shell.Answer = false;
        await page.GroupCommand.ExecuteAsync(null);
        Assert.True(page.CanGroup);
        Assert.Null(page.GroupText);

        _manager.Shell.Answer = true;
        await page.GroupCommand.ExecuteAsync(null);

        Assert.StartsWith("1 review grouped: 5 findings are now 5 to decide", page.GroupText, StringComparison.Ordinal);
        Assert.NotNull(main.Session().Workflow.SavedReview(42)!.Groups);
        Assert.Contains(main.Jobs.Jobs, j => j.Name == "Group findings");
    }

    [Fact]
    public async Task To_do_counts_the_findings_and_the_queue_posts_skips_and_ends()
    {
        var (main, azure) = await Reviewed();
        main.OpenToDo();
        var todo = Assert.IsType<ToDoPageViewModel>(main.Page);
        await todo.Loading;
        Assert.Equal(42, Assert.Single(todo.PullRequests).Id);
        var findings = todo.PullRequests[0].Row.Undecided;
        Assert.True(findings > 0);
        Assert.StartsWith("Go through " + findings, todo.GoThroughLabel, StringComparison.Ordinal);
        Assert.EndsWith(" in 1 pull request", todo.Summary, StringComparison.Ordinal);
        Assert.Equal(findings + todo.Rules.Count, main.Areas.Single(a => a.Area == Area.ToDo).Count);
        Assert.Equal(findings, main.Areas.Single(a => a.Area == Area.Review).Count);
        Assert.True(todo.HasPulse);
        Assert.Equal(1, todo.Pulse!.Reviewed);
        Assert.True(todo.Pulse.TodayCalls > 0);

        // Tray (change polish-tray-menu): the same number, and the queue of the same pull requests.
        var tray = new TrayViewModel(main, new FakeAutostart());
        Assert.Equal("Go through findings (" + findings + ")", tray.FindingsLabel);
        Assert.True(tray.CanGoThrough);
        Assert.True(tray.CanRunReview);
        tray.GoThroughFindings();
        var fromTray = Assert.IsType<FindingQueueViewModel>(main.Page);
        await fromTray.Loading;
        Assert.Equal("1 of " + findings, fromTray.Position);
        main.OpenToDo();
        todo = Assert.IsType<ToDoPageViewModel>(main.Page);
        await todo.Loading;

        todo.GoThroughCommand.Execute(null);
        var queue = Assert.IsType<FindingQueueViewModel>(main.Page);
        await queue.Loading;
        Assert.Equal("1 of " + findings, queue.Position);
        Assert.StartsWith("#42 Add order worker", queue.PullRequest, StringComparison.Ordinal);
        // The bar of the pull request (change change-finding-decision-area, D3): numbers in the line, rules in "Show".
        Assert.Matches(@"^Rules in this review: \d+ with findings", queue.RulesInReview);
        Assert.Contains(queue.RuleGroups[0].Rules, r => r.RuleId == queue.Current!.Finding.RuleId);
        Assert.False(queue.IsRulesOpen);
        queue.ShowRulesCommand.Execute(null);
        Assert.True(queue.IsRulesOpen);
        // The finding once, as it will be posted (D5): message and fix are those of the posted comment.
        var posted = ReviewWorkflow.Comment(queue.Current!);
        Assert.Contains(queue.Current!.Finding.Message, queue.FindingMarkdown, StringComparison.Ordinal);
        Assert.Contains(queue.Current!.Finding.Message, posted, StringComparison.Ordinal);
        if (!string.IsNullOrWhiteSpace(queue.Current!.Finding.Fix))
        {
            Assert.Contains(queue.Current!.Finding.Fix, queue.FindingMarkdown, StringComparison.Ordinal);
            Assert.Contains(queue.Current!.Finding.Fix, posted, StringComparison.Ordinal);
        }

        await queue.PostCommand.ExecuteAsync(null);
        Assert.Contains(azure.Requests, r => r.Method == HttpMethod.Post && r.Path.EndsWith("/threads", StringComparison.Ordinal));
        Assert.Equal(findings - 1, main.Areas.Single(a => a.Area == Area.Review).Count);
        while (!queue.IsDone)
        {
            await queue.SkipCommand.ExecuteAsync(null);
        }

        Assert.Equal(0, main.Areas.Single(a => a.Area == Area.Review).Count);

        Assert.EndsWith("All findings decided.", queue.Message, StringComparison.Ordinal);
        Assert.True(queue.BackCommand.CanExecute(null) || findings == 1);

        main.OpenToDo();
        var after = (ToDoPageViewModel)main.Page;
        await after.Loading;
        Assert.Equal("Nothing waits for a decision.", after.Summary);

        after.OpenReviewCommand.Execute(null);
        Assert.Equal((Area.Review, "prs"), (main.Area, main.PageKey));
        main.OpenToDo();
        ((ToDoPageViewModel)main.Page).OpenTrainCommand.Execute(null);
        Assert.Equal((Area.Train, "rules"), (main.Area, main.PageKey));
    }

    /// <summary>Change show-ready-for-released: the hint of "Rule effectiveness" also stands where rules are released.</summary>
    [Fact]
    public async Task Ready_for_released_is_shown_on_to_do_rules_gym_and_the_rule()
    {
        var (main, _) = await Reviewed();
        main.OpenToDo();
        var before = (ToDoPageViewModel)main.Page;
        await before.Loading;
        var waiting = Assert.Single(before.Rules, r => r.RuleId == "DEMO-003");
        Assert.False(waiting.IsReady);
        Assert.StartsWith("not ready for released yet · checked on 1 pull request (10 needed)", waiting.Why, StringComparison.Ordinal);

        var session = main.Session();
        foreach (var item in session.Workflow.Queue([42]).Where(i => i.Finding.RuleId == "DEMO-003"))
        {
            session.Workflow.Decide(item, TriageDecision.Post, null);
        }

        await session.Workflow.Sharing;
        var config = Path.Join(session.Project.Rules, "yaar.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(config))!.AsObject();
        json["release"] = new System.Text.Json.Nodes.JsonObject { ["minPullRequests"] = 1 };
        File.WriteAllText(config, json.ToJsonString());
        foreach (var id in new[] { "DEMO-001", "DEMO-003" })
        {
            var folder = Directory.CreateDirectory(Path.Join(session.Project.Rules, "evaluation", "results", id)).FullName;
            File.WriteAllText(Path.Join(folder, "20261220-070000.json"),
                $$"""{"rule":"{{id}}","started":"2026-12-20T07:00:00Z","runs":5,"requiredHits":4,"proposal":"model-a","models":[]}""");
        }

        const string ready = "ready for released · checked on 1 pull request · precision 100 %";

        main.OpenToDo();
        var todo = (ToDoPageViewModel)main.Page;
        await todo.Loading;
        Assert.Equal(("DEMO-003", ready, "Release", true), (todo.Rules[0].RuleId, todo.Rules[0].Why, todo.Rules[0].Action, todo.Rules[0].IsReady));
        Assert.Equal(before.Rules.Count, todo.Rules.Count);

        main.Navigate("rules");
        var rules = (RulesPageViewModel)main.Page;
        await rules.Loading;
        await rules.Judging;
        Assert.Equal(new[] { "DEMO-003" }, rules.Rows.Where(r => r.IsReady).Select(r => r.Row.Id));
        Assert.Equal(ready, rules.Rows.Single(r => r.IsReady).ReadinessText);

        main.OpenRule("DEMO-003");
        var rule = (RuleDetailViewModel)main.Page;
        await rule.Loading;
        await rule.Judging;
        Assert.Equal((true, ready), (rule.IsReady, rule.ReadinessText));
        main.OpenRule("DEMO-004");
        rule = (RuleDetailViewModel)main.Page;
        await rule.Loading;
        await rule.Judging;
        Assert.Null(rule.ReadinessText);

        var gym = main.GymPage();
        await gym.Loading;
        await gym.Judging;
        Assert.Equal(new[] { ("DEMO-001", false), ("DEMO-003", true) }, gym.Measured.Select(r => (r.Row.Id, r.IsReady)));
    }

    [Fact]
    public async Task Findings_decided_before_are_marked_and_the_queue_starts_at_an_open_one()
    {
        var (main, azure) = await Reviewed();
        var workflow = main.Session().Workflow;
        var first = workflow.Queue([42])[0];
        workflow.Decide(first, TriageDecision.Skip, null);
        await workflow.Sharing;

        main.OpenQueue([42]);
        var queue = Assert.IsType<FindingQueueViewModel>(main.Page);
        await queue.Loading;

        var decided = Assert.Single(queue.Items, i => i.Decision != "open");
        Assert.Equal("skipped", decided.Decision);
        Assert.StartsWith("Skipped by you on ", decided.DecisionDetail, StringComparison.Ordinal);
        Assert.True(queue.IsDone || queue.Current!.State is null);
        queue.Selected = decided;
        Assert.StartsWith("Skipped by you on ", queue.DecisionNote, StringComparison.Ordinal);
        Assert.False(queue.SkipCommand.CanExecute(null));

        // Change decision (C): P, F and S work again; posting the skipped finding posts it.
        Assert.True(queue.ChangeCommand.CanExecute(null));
        queue.ChangeCommand.Execute(null);
        Assert.True(queue.IsChanging);
        Assert.True(queue.PostCommand.CanExecute(null));
        await queue.PostCommand.ExecuteAsync(null);
        Assert.Equal("posted", decided.Decision);
        Assert.Contains(azure.Requests, r => r.Method == HttpMethod.Post && r.Path.EndsWith("/threads", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Review_run_brings_the_number_of_findings_without_opening_to_do()
    {
        var (main, _) = await Reviewed();

        var review = main.Areas.Single(a => a.Area == Area.Review);
        Assert.True(review.Count > 0);
        Assert.Equal(new[] { "1", review.CountText }, main.Groups.SelectMany(g => g.Items).Select(i => i.Note));
    }

    [Fact]
    public async Task Coming_back_from_the_browser_keeps_the_finding_and_the_typed_comment()
    {
        var (main, _) = await Reviewed();
        main.OpenQueue([42]);
        var queue = (FindingQueueViewModel)main.Page;
        await queue.Loading;
        queue.DecisionComment = "The caller logs it.";
        // What the drop-down of the window does: when its entry leaves the list, it chooses nothing.
        main.Picker.Projects.CollectionChanged += (_, e) =>
        {
            if (e.Action != System.Collections.Specialized.NotifyCollectionChangedAction.Add)
            {
                main.Picker.Current = null;
            }
        };
        var session = main.Session();

        main.Reload(); // the window is activated again

        Assert.Same(queue, main.Page);
        Assert.Same(session, main.Session());
        Assert.Equal("The caller logs it.", queue.DecisionComment);

        // Also when the command line added a project meanwhile.
        _manager.WithProject("another");
        main.Reload();
        Assert.Same(queue, main.Page);
        Assert.Equal(2, main.Picker.Projects.Count);
        Assert.Equal("demo", main.Picker.Current?.Name);
    }

    [Fact]
    public async Task Finding_opens_its_pull_request_at_the_file()
    {
        var (main, _) = await Reviewed();
        main.OpenQueue([42]);
        var queue = (FindingQueueViewModel)main.Page;
        await queue.Loading;
        Assert.Equal("Open PR #42 in Azure DevOps ↗  (O)", queue.OpenInAzureLabel);

        queue.OpenInAzureCommand.Execute(null);

        Assert.Equal("src/Demo/OrderWorker.cs", queue.Current!.Finding.File);
        Assert.Equal(TestManager.CodeRepository + "/pullrequest/42?_a=files&path=%2Fsrc%2FDemo%2FOrderWorker.cs", Assert.Single(_manager.Shell.Opened));
    }

    [Fact]
    public async Task Finding_opens_the_wiki_page_of_its_rule_also_without_an_address_in_yaar_json()
    {
        var (main, azure) = await Reviewed();
        TestManager.Git(main.Picker.Current!.Rules, "remote", "add", "origin", "https://devops.example.local/tfs/DefaultCollection/Demo/_git/rules");
        azure.CodeWiki = true;
        main.OpenQueue([42]);
        var queue = (FindingQueueViewModel)main.Page;
        await queue.Loading;
        await queue.Linking;
        var rule = queue.Current!.Finding.RuleId;
        Assert.Equal($"Rule {rule} in the wiki ↗  (W)", queue.WikiLabel);
        Assert.Null(queue.WikiNote);

        queue.OpenWikiCommand.Execute(null);

        var page = Assert.Single(_manager.Shell.Opened);
        var category = RuleLoader.Load(main.Picker.Current!.Rules).Rules.Single(r => r.Id == rule).Category;
        Assert.Equal($"https://devops.example.local/tfs/DefaultCollection/Demo/_wiki/wikis/Rules?pagePath=/{category}/{rule}", page);
        Assert.Contains($"[Rule {rule} in the wiki]({page})", ReviewWorkflow.Comment(queue.Current!), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Finding_without_a_wiki_says_why_and_opens_the_rule_in_the_manager()
    {
        var (main, _) = await Reviewed();
        main.OpenQueue([42]);
        var queue = (FindingQueueViewModel)main.Page;
        await queue.Loading;
        await queue.Linking;
        Assert.StartsWith("No wiki page for this rule: The rule folder has no remote 'origin'.", queue.WikiNote, StringComparison.Ordinal);

        queue.OpenWikiCommand.Execute(null);

        Assert.Empty(_manager.Shell.Opened);
        Assert.IsType<RuleDetailViewModel>(main.Page);
    }

    [Fact]
    public async Task Wrong_finding_becomes_a_good_case_and_offers_to_measure_again()
    {
        var (main, _) = await Reviewed();
        main.OpenQueue([42]);
        var queue = (FindingQueueViewModel)main.Page;
        await queue.Loading;
        var rule = queue.Current!.Finding.RuleId;
        var index = queue.Position;
        var rules = main.Picker.Current!.Rules;
        var focused = 0;
        queue.FocusCommentRequested += (_, _) => focused++;
        Assert.Equal(FindingQueueViewModel.CommentName, queue.CommentLabel);
        Assert.StartsWith("Kept with your decision, not posted in the pull request.", queue.CommentHint, StringComparison.Ordinal);

        // F with an empty field stores nothing: the focus goes into the field and the page says why (D2).
        await queue.WrongCommand.ExecuteAsync(null);
        Assert.Equal(FindingQueueViewModel.WrongNeedsComment, queue.CommentProblem);
        Assert.Equal(1, focused);
        Assert.Equal(index, queue.Position);
        Assert.Empty(ExpectedFindings.FeedbackFiles(rules, rule));

        queue.DecisionComment = "The exception is logged\nby the caller.";
        Assert.Null(queue.CommentProblem);
        Assert.False(queue.HasCommentPreview);
        await queue.WrongCommand.ExecuteAsync(null);
        await queue.Publishing;

        Assert.Equal("", queue.DecisionComment);
        Assert.Equal($"Measure {rule} again now", queue.MeasureAgainLabel);
        Assert.Equal("Test cases stay local: the rule folder has no remote 'origin'", queue.PublishText);
        var added = ExpectedFindings.Load(rules).For(rule).Single(c => c.Reason is not null);
        Assert.StartsWith("good: false positive in pull request 42", added.Name, StringComparison.Ordinal);
        Assert.Equal("The exception is logged\nby the caller.", added.Reason);
        Assert.Equal(Assert.Single(ExpectedFindings.FeedbackFiles(rules, rule)), Assert.Single(new PublishService(_manager.Context().Environment).FeedbackFiles(rules)));

        TestManager.Git(rules, "add", "-A");
        TestManager.Git(rules, "commit", "-m", "feedback");
        Assert.Empty(new PublishService(_manager.Context().Environment).FeedbackFiles(rules));

        main.OpenRule(rule);
        var detail = (RuleDetailViewModel)main.Page;
        await detail.Loading;
        var row = Assert.Single(detail.Cases, c => c.Comment == "The exception is logged\nby the caller.");
        Assert.Equal("The exception is logged by the caller.", row.Reason);
    }

    [Fact]
    public async Task One_comment_field_keeps_two_lines_for_skip_and_its_text_per_finding()
    {
        var (main, _) = await Reviewed();
        main.OpenQueue([42]);
        var queue = (FindingQueueViewModel)main.Page;
        await queue.Loading;
        var first = queue.Current!;

        queue.DecisionComment = "Not worth it:\n- generated code";
        Assert.True(queue.HasCommentPreview);
        if (queue.Items.Count > 1)
        {
            // Another finding has its own text; coming back finds the text again.
            queue.NextCommand.Execute(null);
            Assert.Equal("", queue.DecisionComment);
            queue.BackCommand.Execute(null);
            Assert.Equal("Not worth it:\n- generated code", queue.DecisionComment);
        }

        await queue.SkipCommand.ExecuteAsync(null);

        var decided = main.Session().Workflow.Decisions(42).Single(d => d.RuleId == first.Finding.RuleId && d.Line == first.Finding.Line);
        Assert.Equal(TriageDecision.Skip, decided.Decision);
        Assert.Equal("Not worth it:\n- generated code", decided.Reason);
        var row = queue.Items.Single(i => i.Item.Finding.Number == first.Finding.Number);
        Assert.DoesNotContain("\n", row.DecisionDetail ?? "", StringComparison.Ordinal);
        queue.Selected = row;
        Assert.Contains(":\n\nNot worth it:\n- generated code", queue.DecisionNote, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Changing_a_posted_finding_says_that_the_text_goes_into_the_pull_request()
    {
        var (main, _) = await Reviewed();
        main.OpenQueue([42]);
        var queue = (FindingQueueViewModel)main.Page;
        await queue.Loading;
        var first = queue.Items[0];
        await queue.PostCommand.ExecuteAsync(null);
        queue.Selected = first;
        Assert.False(queue.IsWithdrawing);

        queue.ChangeCommand.Execute(null);

        Assert.True(queue.IsWithdrawing);
        Assert.StartsWith(FindingQueueViewModel.WithdrawnHint, queue.CommentHint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missed_problem_belongs_to_the_pull_request_and_needs_a_comment()
    {
        var (main, _) = await Reviewed();
        main.OpenQueue([42]);
        var queue = (FindingQueueViewModel)main.Page;
        await queue.Loading;

        queue.OpenMissedCommand.Execute(null);
        var missed = Assert.IsType<MissedProblemViewModel>(queue.Missed);
        Assert.Equal(42, missed.PullRequest);
        var rule = missed.Rules[0];
        missed.Rule = rule;
        missed.File = "src/Demo/OrderWorker.cs";
        missed.Line = "5";
        Assert.False(missed.AddCommand.CanExecute(null)); // "What did the rule miss?" is empty
        missed.Comment = "The exception is swallowed.";
        await missed.AddCommand.ExecuteAsync(null);

        Assert.StartsWith(rule + ": test case 'bad: missed in pull request 42 src/Demo/OrderWorker.cs:5'", missed.Message, StringComparison.Ordinal);
        Assert.Equal($"Measure {rule} again now", queue.MeasureAgainLabel);
        var rules = main.Picker.Current!.Rules;
        Assert.Contains(ExpectedFindings.Load(rules).For(rule), c => c.Reason == "The exception is swallowed." && c.Expect == Expectation.Finding);
        queue.CloseMissedCommand.Execute(null);
        Assert.Null(queue.Missed);
    }

    [Fact]
    public async Task Missed_problem_is_offered_for_a_review_that_found_nothing()
    {
        var (main, _) = await Reviewed();
        var workflow = main.Session().Workflow;
        ReviewStore.Save(workflow.Reviews, workflow.SavedReview(42)! with { Findings = [] });
        main.OpenPullRequests();
        var prs = Assert.IsType<PullRequestsPageViewModel>(main.Page);
        await prs.Loading;
        main.References.OpenPullRequestCommand.Execute(Assert.Single(prs.Rows).Id);
        var queue = Assert.IsType<FindingQueueViewModel>(main.Page);
        await queue.Loading;

        Assert.Null(queue.Current);
        Assert.StartsWith("#42 ", queue.PullRequest, StringComparison.Ordinal);
        Assert.Equal("the review found nothing", queue.Position);
        Assert.False(queue.PostCommand.CanExecute(null));
        Assert.True(queue.OpenMissedCommand.CanExecute(null));
        queue.OpenMissedCommand.Execute(null);
        Assert.Equal("Report a missed problem in #42", queue.Missed!.Title);
    }

    [Fact]
    public async Task Missed_problem_needs_a_review()
    {
        var (main, _) = await Reviewed();
        main.OpenQueue([4711]);
        var queue = Assert.IsType<FindingQueueViewModel>(main.Page);
        await queue.Loading;

        Assert.Equal("no findings wait for a decision", queue.Position);
        Assert.False(queue.OpenMissedCommand.CanExecute(null));
    }

    [Fact]
    public async Task Shared_icon_says_in_words_what_it_means()
    {
        var (main, _) = await Reviewed();
        main.OpenPullRequests();
        var prs = Assert.IsType<PullRequestsPageViewModel>(main.Page);
        await prs.Loading;
        var row = Assert.Single(prs.Rows);
        Assert.Equal("only here", row.Shared);
        Assert.Equal("Only here: on this computer, no YAAR server is set", row.SharedHint);

        // Every state has its own words; an unknown one would read "Not reviewed".
        var hints = new[] { "shared", "waiting", "from a colleague", "only here", "–" }.Select(state =>
        {
            row.Shared = state;
            return row.SharedHint;
        }).ToList();
        Assert.Equal(5, hints.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Pull_requests_page_shows_changes_since_the_review_and_last_run_the_overview()
    {
        var (main, azure) = await Reviewed();
        main.OpenPullRequests();
        var prs = Assert.IsType<PullRequestsPageViewModel>(main.Page);
        await prs.Loading;
        var row = Assert.Single(prs.Rows);
        Assert.Equal("up to date", row.State);

        azure.SourceCommit = new string('a', 40);
        prs.Reload();
        await prs.Loading;
        prs.View = "Changed since review";
        Assert.Equal("changed since review", Assert.Single(prs.Rows).State);

        main.OpenLastRun();
        var last = Assert.IsType<LastRunPageViewModel>(main.Page);
        await last.Loading;
        Assert.Contains("42", last.Text, StringComparison.Ordinal);
        Assert.True(last.OpenPageCommand.CanExecute(null));

        var tab = Assert.IsType<OverviewTab>(last.SelectedTab);
        Assert.Equal(new[] { "", "PR", "Title", "Author" }, tab.Columns.Take(tab.Frozen));
        last.CellCommand.Execute(new GridCell(0, 1));
        Assert.StartsWith("#42", last.CellTitle, StringComparison.Ordinal);
        Assert.NotEmpty(last.CellFindings);
        Assert.True(last.GoThroughCellCommand.CanExecute(null));
        var rule = tab.Table.RuleIds!.ToList().FindIndex(id => id is not null);
        last.CellCommand.Execute(new GridCell(0, rule));
        Assert.Contains(" · " + tab.Table.RuleIds![rule], last.CellTitle, StringComparison.Ordinal);
        last.CellCommand.Execute(new GridCell(tab.Rows.Count - 1, rule));
        Assert.Null(last.CellTitle);

        last.AllCommand.Execute(null);
        await last.Loading;
        Assert.True(last.ShowsAll);
        Assert.Equal("Only hits", last.AllLabel);
    }

    [Fact]
    public async Task Pages_without_azure_devops_show_the_problem_and_stay_usable()
    {
        _manager.WithModels().WithProject("app");
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.6.0", installed: false), _manager.Shell, () => 0));

        main.OpenToDo();
        var todo = Assert.IsType<ToDoPageViewModel>(main.Page);
        await todo.Loading;

        Assert.StartsWith("Pull requests not readable", todo.Problem, StringComparison.Ordinal);
        Assert.Equal("Nothing waits for a decision.", todo.Summary);
    }
}
