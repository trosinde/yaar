using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Yaar.Web.EndToEnd;

/// <summary>Phase 3 (change add-web-gym) in the browser against the fake model: an admin measures the draft rule DEMO-001,
/// sees the result, releases it as observe and pushes the commit to the rule repository; a reviewer has no Train.</summary>
public sealed partial class GymTests : IAsyncDisposable
{
    private readonly Browser _browser = new();

    public ValueTask DisposeAsync() => _browser.DisposeAsync();

    [Fact]
    public async Task Admin_measures_releases_and_pushes_a_rule()
    {
        Browser.RequireStage("gym");
        var admin = await _browser.NewPageAsync();
        await Browser.SignInAsync(admin, "admin", Browser.AdminPassword);
        await admin.GotoAsync("/project/select?name=review-demo&back=/train");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Rules", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByText("DEMO-001").First).ToBeVisibleAsync();

        // "Measure untested" asks first, with the estimate (change add-web-train-parity); Cancel starts nothing.
        await admin.GetByRole(AriaRole.Button, new() { Name = "Measure untested" }).ClickAsync();
        await Assertions.Expect(admin.GetByTestId("estimate")).ToContainTextAsync("model call");
        await admin.GetByRole(AriaRole.Link, new() { Name = "Cancel", Exact = true }).ClickAsync();

        await admin.GetByRole(AriaRole.Button, new() { Name = "Measure DEMO-001" }).ClickAsync();

        // First the estimate (change add-web-cost-estimate), then "Start" queues the measurement.
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Measure DEMO-001?" })).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByTestId("estimate")).ToContainTextAsync("model call");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Start", Exact = true }).ClickAsync();
        await Assertions.Expect(admin).ToHaveURLAsync(JobsUrl());
        await Assertions.Expect(admin.GetByTestId("job-state").First).ToHaveTextAsync(Ended(), new() { Timeout = 240_000 });
        if (await admin.GetByTestId("job-state").First.InnerTextAsync() != "done")
        {
            Assert.Fail("The measurement failed: " + await admin.Locator("tbody tr").First.InnerTextAsync());
        }

        await admin.GotoAsync("/train/rule?id=DEMO-001");
        await Assertions.Expect(admin.GetByTestId("gym-table")).ToBeVisibleAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Release as observe" }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Commit and push on the page Rules sends it to the rule repository.")).ToBeVisibleAsync();

        await admin.GotoAsync("/train");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Write examples" }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Examples written into")).ToBeVisibleAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Commit and push" }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Pushed:")).ToBeVisibleAsync(new() { Timeout = 60_000 });
        await Assertions.Expect(admin.GetByTestId("rules-state")).ToContainTextAsync("0 commit(s) to push");
        await Browser.SignOutAsync(admin);

        var reviewer = await _browser.NewPageAsync();
        await Browser.SignInAsync(reviewer, "vera", Browser.NewPassword);
        await Assertions.Expect(Browser.RailLink(reviewer, "Train")).ToHaveCountAsync(0);
        await reviewer.GotoAsync("/train");
        await Assertions.Expect(reviewer.GetByText("You have no access to this page.")).ToBeVisibleAsync();
    }

    [GeneratedRegex("/jobs$")]
    private static partial Regex JobsUrl();

    [GeneratedRegex("^(done|failed)$")]
    private static partial Regex Ended();
}
