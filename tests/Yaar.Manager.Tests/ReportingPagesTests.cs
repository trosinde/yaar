using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>The pages of the Reporting area (change add-manager-reporting) with a fake Azure DevOps and fake models.</summary>
public sealed class ReportingPagesTests : IDisposable
{
    private readonly TestManager _manager = new();

    public void Dispose() => _manager.Dispose();

    private async Task<MainViewModel> Main()
    {
        _manager.WithReview();
        var main = new MainViewModel(_manager.Context(), new UpdateViewModel(new FakeUpdates("0.7.0", installed: false), _manager.Shell, () => 0));
        await main.Picker.Loading;
        main.ShowArea(Area.Reporting);
        return main;
    }

    [Fact]
    public async Task Costs_page_without_a_rule_remote_shows_this_computer_only()
    {
        var main = await Main();
        main.Navigate("costs");
        var page = Assert.IsType<CostsPageViewModel>(main.Page);
        await page.Loading;

        Assert.True(page.HasReport);
        Assert.Equal("The rule folder has no remote 'origin': costs of this computer only.", page.DataText);
        page.PlannedRules = "many";
        page.PlanCommand.Execute(null);
        Assert.StartsWith("Planned rules: a whole number", page.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Performance_page_shows_the_periods_and_the_marks()
    {
        var main = await Main();
        main.Navigate("performance");
        var page = Assert.IsType<PerformancePageViewModel>(main.Page);
        await page.Loading;

        Assert.Null(page.Problem);
        Assert.True(page.HasReport);
        Assert.Equal(new[] { "Day", "Week", "Month", "Year" }, page.Periods.Select(p => p.Period));
        Assert.Equal(4, page.Cards.Count);
        Assert.StartsWith("Data of ", page.DataText, StringComparison.Ordinal);
        Assert.Contains("Removal candidate", PerformancePageViewModel.MarksText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reading_costs_is_a_job_in_the_jobs_list()
    {
        var main = await Main();
        await ((QualityReportViewModel)main.Page).Loading;
        main.Navigate("costs");
        var page = Assert.IsType<CostsPageViewModel>(main.Page);
        await page.Loading;

        var job = Assert.Single(main.Jobs.Jobs, j => j.Name == "Read costs of demo");
        Assert.Equal("done", job.Status);
        Assert.Null(page.Problem);
        Assert.True(job.CanStop);
        Assert.False(page.IsBusy);

        main.Navigate("todo");
        job.OpenCommand.Execute(null);
        Assert.IsType<CostsPageViewModel>(main.Page);
    }

    [Fact]
    public async Task Costs_chart_has_a_bar_per_month_and_a_click_selects_the_month()
    {
        // Change fix-costs-count-every-call: execution and training per month, calls without price named, never 0.
        var main = await Main();
        await ((QualityReportViewModel)main.Page).Loading;
        var rules = Path.GetFullPath(Path.Join(_manager.Root, "rules-demo"));
        var outbox = new Yaar.Core.Stats.UsageOutbox(_manager.Variables["YAAR_STATS"]!);
        var now = DateTimeOffset.Now;
        void Write(string id, decimal? cost, string model) => outbox.Write(new Yaar.Core.Stats.UsageRecord(id, now.AddMinutes(-1), "local", "0.0.0-test",
            Yaar.Core.Stats.UsageRecord.LocalPrefix + rules, "abc", TestManager.CodeRepository, 42, "def",
            [new Yaar.Core.Stats.UsageEntry("DEMO-001", Yaar.Core.Review.RuleOutcome.Checked, 0, model, 1000, 100, cost, "observe")]));
        Write("a", 2m, "model-a");
        Write("b", null, "copilot/model-c");

        main.Navigate("costs");
        var page = Assert.IsType<CostsPageViewModel>(main.Page);
        await page.Loading;

        var bar = Assert.Single(page.Bars);
        Assert.Equal(1d, bar.Execution);
        Assert.Equal(0d, bar.Training);
        Assert.Equal("+ 1 call without price", bar.UnpricedText);
        Assert.StartsWith("2.00 USD + 1 call without price", page.Cards[0].Value, StringComparison.Ordinal);
        Assert.StartsWith("1 call without price: copilot/model-c (1)", page.UnpricedText, StringComparison.Ordinal);
        page.SelectedMonth = null;
        page.SelectBarCommand.Execute(bar);
        Assert.Same(bar.Source, page.SelectedMonth!.Source);
    }

    [Fact]
    public async Task Quality_report_shows_observe_findings_when_no_rule_is_released()
    {
        // Change fix-quality-report-rule-scope: no fake zero when every rule is in observe.
        var main = await Main();
        var page = (QualityReportViewModel)main.Page;
        await page.Loading;
        Assert.Equal("released", page.ScopeChoice);
        Assert.Null(page.ScopeNotice);
        var file = Path.Join(_manager.Root, "rules-demo", "rules", "naming", "naming-guideline.md");
        File.WriteAllText(file, File.ReadAllText(file).Replace("status: released", "status: observe", StringComparison.Ordinal));

        page.Reload();
        await page.Loading;

        Assert.Equal("released and observe", page.ScopeChoice);
        Assert.Equal("No released rule yet – showing observe rules. Observe findings are not posted.", page.ScopeNotice);

        page.ScopeChoice = "released";
        await page.Loading;

        Assert.StartsWith("No released rule in this project.", page.ScopeNotice, StringComparison.Ordinal);
        Assert.Equal("–", page.Cards[0].Value);
        Assert.Equal("No rule in scope", page.EmptyText);
        Assert.True(page.GroupsEmpty);
    }

    [Fact]
    public async Task Reports_that_ask_azure_devops_are_jobs()
    {
        var main = await Main();
        await ((QualityReportViewModel)main.Page).Loading;
        main.Navigate("coverage");
        await ((CoverageViewModel)main.Page).Loading;
        main.Navigate("impact");
        var impact = (EffectivenessViewModel)main.Page;
        await impact.Loading;
        impact.ThreadsCommand.Execute(null);
        await impact.Loading;

        Assert.Equal(new[] { "Read comment threads of demo", "Read quality report of demo", "Read review coverage of demo" },
            main.Jobs.Jobs.Select(j => j.Name).Order(StringComparer.Ordinal));
        Assert.All(main.Jobs.Jobs, j => Assert.Equal("done", j.Status));
    }

    [Fact]
    public async Task Quality_report_reviews_new_pull_requests_after_a_question_and_exports_markdown()
    {
        var main = await Main();
        main.Navigate("report");
        var page = Assert.IsType<QualityReportViewModel>(main.Page);
        await page.Loading;

        Assert.Null(page.Problem);
        Assert.Equal("1 PRs · 0 reviewed · 1 new", page.PlanText);
        Assert.StartsWith("Review 1 new PRs · ≈ ", page.ReviewNewLabel, StringComparison.Ordinal);

        await page.ReviewNewCommand.ExecuteAsync(null);
        await page.Loading;

        Assert.StartsWith("Review 1 pull requests with the released rules?", _manager.Shell.Questions[^1], StringComparison.Ordinal);
        Assert.Equal("1 reviewed, 0 not done.", page.Message);
        Assert.Equal(1, page.Report!.Reviewed);
        Assert.Equal("Nothing new to review", page.ReviewNewLabel);
        Assert.Equal(4, page.Cards.Count);
        Assert.NotEmpty(page.Months);

        page.ExportCommand.Execute(null);
        var file = Assert.Single(_manager.Shell.Opened);
        Assert.EndsWith(".md", file, StringComparison.Ordinal);
        Assert.Contains("# Quality report · demo", File.ReadAllText(file), StringComparison.Ordinal);
        Assert.Contains("<h1>Quality report · demo</h1>", File.ReadAllText(Path.ChangeExtension(file, ".html")), StringComparison.Ordinal);

        page.Compare = true;
        await page.Loading;
        Assert.StartsWith("Compared with ", page.ComparisonText, StringComparison.Ordinal);
        Assert.Contains(" · no reviewed PR in ", page.Cards[0].Note, StringComparison.Ordinal);
        Assert.Contains(page.Report!.Rules, r => r.Trend == "new");
        page.ExportCommand.Execute(null);
        Assert.Contains("## Compared with ", File.ReadAllText(_manager.Shell.Opened[^1]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rule_effectiveness_lists_the_rules_in_review_and_selects_an_observe_rule()
    {
        var main = await Main();
        main.Navigate("impact");
        var page = Assert.IsType<EffectivenessViewModel>(main.Page);
        await page.Loading;

        Assert.Null(page.Problem);
        Assert.Contains(page.Rows, r => r.Row.RuleId == "DEMO-004" && r.Status == "released");
        Assert.Equal("observe", page.Selected!.Status);
        Assert.True(page.ReleaseCommand.CanExecute(null));
        Assert.StartsWith("From 0 reviews", page.Summary, StringComparison.Ordinal);
        Assert.Null(page.PendingText);

        await page.CollectCommand.ExecuteAsync(null);
        await page.Loading;
        Assert.NotNull(page.Message);

        page.GymCommand.Execute(null);
        Assert.IsType<GymPageViewModel>(main.Page);
    }

    [Fact]
    public async Task Review_coverage_keeps_the_reviewer_group_per_project()
    {
        var main = await Main();
        main.Navigate("coverage");
        var page = Assert.IsType<CoverageViewModel>(main.Page);
        await page.Loading;
        Assert.Equal(0, page.Report!.Completed);

        page.Group = "[Demo]\\Architecture";
        page.ApplyCommand.Execute(null);
        await page.Loading;

        Assert.Equal("[Demo]\\Architecture", page.Report!.Group);
        main.Navigate("report");
        main.Navigate("coverage");
        Assert.Equal("[Demo]\\Architecture", Assert.IsType<CoverageViewModel>(main.Page).Group);
    }

    [Fact]
    public async Task Wrong_dates_are_reported_and_nothing_loads()
    {
        var main = await Main();
        main.Navigate("coverage");
        var page = Assert.IsType<CoverageViewModel>(main.Page);
        await page.Loading;

        page.From = "18.12.2026";
        page.ApplyCommand.Execute(null);

        Assert.Equal("Dates as yyyy-MM-dd, from before to.", page.Problem);
    }
}
