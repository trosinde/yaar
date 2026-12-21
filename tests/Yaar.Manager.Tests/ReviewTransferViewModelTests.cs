using Yaar.Core;
using Yaar.Core.Review;
using Yaar.Manager.Core;

namespace Yaar.Manager.Tests;

/// <summary>Settings › "Export and import" › Review results (change add-review-transfer, decision 124). Synthetic data only.</summary>
public sealed class ReviewTransferViewModelTests : IDisposable
{
    private readonly TestManager _old = new();
    private readonly TestManager _new = new();

    public void Dispose()
    {
        _old.Dispose();
        _new.Dispose();
    }

    private string File => Path.Join(_old.Root, "demo.yaar-reviews");

    private static async Task<SettingsViewModel> Open(TestManager manager)
    {
        var main = new MainViewModel(manager.Context(), new UpdateViewModel(new FakeUpdates("0.5.0", installed: false), manager.Shell, () => 0));
        await main.Picker.Loading;
        main.OpenSettings(SettingsViewModel.TransferSection);
        return Assert.IsType<SettingsViewModel>(main.Page);
    }

    private static ReviewResult Review() =>
        new(TestManager.CodeRepository, 42, "Add order worker", "refs/heads/feature", new string('a', 40), new string('b', 40), TestManager.CodeRepository, null,
            ["DEMO-001"], [], [],
            [new ReviewFinding(1, "DEMO-001", "Exceptions", "L2", Severity.Major, RuleStatus.Observe, "src/Demo/OrderWorker.cs", 11, "Exception is swallowed.", null)],
            0.25m, [new RuleRun("DEMO-001", RuleOutcome.Finding, 1, "m", 100, 20, 0.25m)]);

    [Fact]
    public async Task Review_results_card_exports_and_imports()
    {
        _old.WithProject("demo");
        _new.WithProject("demo");
        ReviewStore.Save(_old.Variables["YAAR_REVIEWS"]!, Review());

        var oldSettings = await Open(_old);
        var export = oldSettings.ReviewTransfer;
        Assert.Equal("demo", export.Project);
        _old.Shell.Chosen = File;
        await export.ExportCommand.ExecuteAsync();
        Assert.Null(export.ExportProblem);
        Assert.Equal("Saved: 1 pull requests, 1 reviews.", export.ExportMessage);

        var import = (await Open(_new)).ReviewTransfer;
        _new.Shell.Chosen = File;
        await import.ChooseCommand.ExecuteAsync();
        Assert.Null(import.ImportProblem);
        var row = Assert.Single(import.Rows);
        Assert.Equal(("new", true), (row.State, row.IsChosen));
        Assert.Equal("Import 1 pull request", import.ImportLabel);
        await import.ImportCommand.ExecuteAsync();

        Assert.Null(import.ImportProblem);
        Assert.StartsWith("Imported 1 pull requests.", import.Result, StringComparison.Ordinal);
        var imported = ReviewStore.Load(_new.Variables["YAAR_REVIEWS"]!, TestManager.CodeRepository, 42);
        Assert.NotNull(imported.Imported);
        Assert.False(import.HasPreview);
    }

    [Fact]
    public void Imported_review_is_marked_in_the_list()
    {
        var imported = Review() with { Imported = new ReviewImport(DateTimeOffset.UnixEpoch, new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero)) };
        var pullRequest = new PullRequestInfo(42, "Add order worker", "Synthetic Author", "refs/heads/feature", "refs/heads/main", new string('a', 40),
            new string('b', 40), DateTimeOffset.UnixEpoch, TestManager.CodeRepository);

        var item = new PullRequestItem(new Yaar.Application.PullRequestRow(pullRequest, imported, false, 1, 1));

        Assert.Contains(" · imported 2026-12-2", item.LastReview, StringComparison.Ordinal);
        Assert.DoesNotContain("imported", new PullRequestItem(new Yaar.Application.PullRequestRow(pullRequest, Review(), false, 1, 1)).LastReview, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Review_of_an_unknown_repository_cannot_be_chosen()
    {
        _old.WithProject("demo");
        _new.WithProject("demo");
        var projects = _new.Variables[ProjectSettings.EnvironmentVariable]!;
        ProjectSettings.Save(projects, ProjectSettings.Find(projects, "demo") with { Repository = "https://devops.example.local/tfs/DefaultCollection/Demo/_git/other" });
        ReviewStore.Save(_old.Variables["YAAR_REVIEWS"]!, Review());
        var export = (await Open(_old)).ReviewTransfer;
        _old.Shell.Chosen = File;
        await export.ExportCommand.ExecuteAsync();

        var import = (await Open(_new)).ReviewTransfer;
        _new.Shell.Chosen = File;
        await import.ChooseCommand.ExecuteAsync();

        var row = Assert.Single(import.Rows);
        Assert.Equal(("not possible", false), (row.State, row.CanChoose));
        Assert.Equal("Import 0 pull requests", import.ImportLabel);
        Assert.False(import.ImportCommand.CanExecute(null));
    }
}
