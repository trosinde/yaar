using Microsoft.Playwright;

namespace Yaar.Web.EndToEnd;

/// <summary>New rules from review comments without OpenCode (change add-comment-analysis, decision 118) in the browser against
/// the fake Azure DevOps (completed pull request 40 with two invented reviewers) and the fake model: scan, choose, collect,
/// estimate, find candidates, write a draft that the gym measures next; a reviewer has no access.</summary>
public sealed class NewRulesTests : IAsyncDisposable
{
    private readonly Browser _browser = new();

    public ValueTask DisposeAsync() => _browser.DisposeAsync();

    [Fact]
    public async Task Admin_finds_candidates_and_creates_a_draft_that_is_measured()
    {
        Browser.RequireStage("discovery");
        var admin = await _browser.NewPageAsync();
        await Browser.SignInAsync(admin, "admin", Browser.AdminPassword);
        await admin.GotoAsync("/project/select?name=review-demo&back=/train/new");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "New rules", Exact = true })).ToBeVisibleAsync();

        // Whose comments: a scan as a job, then ticks saved in yaar.json of the rule folder. No counts per person.
        await admin.GetByRole(AriaRole.Button, new() { Name = "Scan who wrote comments" }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Zoe Reviewer")).ToBeVisibleAsync(new() { Timeout = 120_000 });
        await admin.GetByLabel("Zoe Reviewer").CheckAsync();
        await admin.GetByLabel("Ben Reviewer").CheckAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Save choice" }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Saved in yaar.json: 2 people.")).ToBeVisibleAsync();

        // Collecting asks no model; the estimate comes before the first paid call (decision 112).
        await admin.GetByRole(AriaRole.Button, new() { Name = "Collect comments" }).ClickAsync();
        await Assertions.Expect(admin.GetByTestId("collected")).ToContainTextAsync("2 review comments collected", new() { Timeout = 120_000 });
        await admin.GetByRole(AriaRole.Button, new() { Name = "Find candidates" }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Read 2 review comments with gpt-4.1-mini?" })).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByTestId("estimate")).ToContainTextAsync("model call");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Start", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByTestId("candidates")).ToContainTextAsync("Log caught exceptions", new() { Timeout = 120_000 });
        await Assertions.Expect(admin.GetByTestId("candidates")).Not.ToContainTextAsync("Reviewer");

        // A draft from the candidate, measured in the gym right after.
        await admin.GetByLabel("Choose c1").CheckAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Create drafts and measure" }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Write 1 draft rule(s) and measure them?" })).ToBeVisibleAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Start", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Measure DEMO-006")).ToBeVisibleAsync(new() { Timeout = 120_000 });
        await admin.GotoAsync("/train");
        await Assertions.Expect(admin.GetByText("Log caught exceptions")).ToBeVisibleAsync();
        await Browser.SignOutAsync(admin);

        var reviewer = await _browser.NewPageAsync();
        await Browser.SignInAsync(reviewer, "vera", Browser.NewPassword);
        await reviewer.GotoAsync("/train/new");
        await Assertions.Expect(reviewer.GetByText("You have no access to this page.")).ToBeVisibleAsync();
    }
}
