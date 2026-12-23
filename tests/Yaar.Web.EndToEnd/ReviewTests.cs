using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Yaar.Web.EndToEnd;

/// <summary>Phase 2 (change add-web-review) in the browser against the fake Azure DevOps and the fake model: an admin of the
/// project starts a review by hand, the job runs in the container, the finding is posted; a reviewer sees the result,
/// decides a finding and has no "Review selected".</summary>
public sealed partial class ReviewTests : IAsyncDisposable
{
    private const string Code = "http://fake:8080/tfs/DefaultCollection/Demo/_git/app";
    private readonly Browser _browser = new();

    public ValueTask DisposeAsync() => _browser.DisposeAsync();

    [Fact]
    public async Task Admin_starts_a_review_reviewer_goes_through_the_findings()
    {
        Browser.RequireStage("review");
        var admin = await _browser.NewPageAsync();
        await Browser.SignInAsync(admin, "admin", Browser.AdminPassword);
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();

        // A project on the fake services.
        await admin.GotoAsync("/admin/projects");
        await admin.GetByLabel("Name", new() { Exact = true }).FillAsync("review-demo");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Add project", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Settings", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByText("review-demo").First).ToBeVisibleAsync();
        await admin.GetByLabel("Technical user").FillAsync("svc-yaar-review");
        await admin.GetByLabel("Access token (PAT)").FillAsync("fake-token");
        await admin.GetByLabel("Rules repository").FillAsync("file:///e2e/rules.git");
        await admin.GetByLabel("Code repositories, one address per line").FillAsync(Code);
        await admin.GetByLabel("Endpoint", new() { Exact = true }).FillAsync("http://fake:8080/v1");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Settings saved.")).ToBeVisibleAsync();

        // Without an API key the pull requests can be read, but no review can start (decision 87).
        await admin.GotoAsync("/project/select?name=review-demo&back=/review");
        await Assertions.Expect(admin.GetByText("Add order worker")).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByTestId("no-model-access")).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Button, new() { Name = "Review selected", Exact = true })).ToHaveCountAsync(0);
        await admin.GetByRole(AriaRole.Link, new() { Name = "Set up model access" }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Settings", Exact = true })).ToBeVisibleAsync();
        await admin.GetByLabel("API key of this project").FillAsync("fake-key");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Settings saved.")).ToBeVisibleAsync();

        // A reviewer of this project.
        await admin.GotoAsync("/admin/users/new");
        await admin.GetByLabel("User name", new() { Exact = true }).FillAsync("vera");
        await admin.GetByLabel("Display name", new() { Exact = true }).FillAsync("Vera Reviewer");
        await admin.GetByLabel("Role in review-demo").SelectOptionAsync(new SelectOptionValue { Label = "Reviewer" });
        await admin.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }).ClickAsync();
        var vera = (await admin.GetByTestId("one-time-password").InnerTextAsync()).Trim();

        // Review by hand: only admins have the button.
        await admin.GotoAsync("/project/select?name=review-demo&back=/review");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Open pull requests" })).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByText("Add order worker")).ToBeVisibleAsync();
        await admin.GetByLabel("Select 42").CheckAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Review selected", Exact = true }).ClickAsync();

        // First the estimate (change add-web-cost-estimate): nothing is queued before "Start".
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Review 1 pull request?" })).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByTestId("estimate")).ToContainTextAsync("model call");
        await Assertions.Expect(admin).Not.ToHaveURLAsync(JobsUrl());
        await admin.GetByRole(AriaRole.Button, new() { Name = "Start", Exact = true }).ClickAsync();
        await Assertions.Expect(admin).ToHaveURLAsync(JobsUrl());
        await Assertions.Expect(admin.GetByTestId("job-state").First).ToHaveTextAsync(Done(), new() { Timeout = 180_000 });
        if (await admin.GetByTestId("job-state").First.InnerTextAsync() != "done")
        {
            Assert.Fail("The review failed: " + await admin.Locator("tbody tr").First.InnerTextAsync());
        }

        // Today's cost on To do, for the admin of the project only.
        await admin.GotoAsync("/");
        await Assertions.Expect(admin.GetByTestId("today")).ToContainTextAsync("model calls in reviews");

        // Reporting in the browser (change add-web-reporting): the quality report over the saved review, with open pull
        // requests, and its download; reading costs nothing.
        await admin.GotoAsync("/reporting/quality?open=1&scope=observe");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Quality report", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByTestId("quality-cards")).ToContainTextAsync("PRs with critical or major");
        await Assertions.Expect(admin.GetByTestId("quality-rules")).ToBeVisibleAsync();
        var download = await admin.Context.APIRequest.GetAsync("/reporting/quality/export?format=html&open=1&scope=observe");
        Assert.Equal(200, download.Status);
        Assert.Contains("Quality report", await download.TextAsync(), StringComparison.Ordinal);
        await admin.GotoAsync("/reporting/effectiveness");
        await Assertions.Expect(admin.GetByRole(AriaRole.Button, new() { Name = "Collect statistics now" })).ToBeVisibleAsync();
        await admin.GotoAsync("/reporting/coverage");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Review coverage", Exact = true })).ToBeVisibleAsync();
        await admin.GotoAsync("/reporting/costs");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Costs", Exact = true })).ToBeVisibleAsync();
        await admin.GotoAsync("/admin/costs");
        await Assertions.Expect(admin.GetByTestId("server-costs-sum")).ToBeVisibleAsync();
        // Performance (change add-performance-reporting): the review above is counted with its time.
        await admin.GotoAsync("/reporting/performance");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Performance", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByTestId("performance-periods")).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByTestId("performance-rules")).ToBeVisibleAsync();
        await admin.GotoAsync("/admin/performance");
        await Assertions.Expect(admin.GetByTestId("server-performance")).ToBeVisibleAsync();

        // The finding of the fake model; the admin posts the first one to the fake Azure DevOps.
        await admin.GotoAsync("/review/findings?repo=0&pr=42");
        await Assertions.Expect(admin.GetByText("Exception is swallowed.").First).ToBeVisibleAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Post", Exact = true }).First.ClickAsync();
        await Assertions.Expect(admin.GetByTestId("decision").First).ToContainTextAsync("posted by admin");

        // Ids of rules and pull requests are links on every page (change add-reference-links, D7 stage 2).
        await LinkCheck.EveryPageAsync(admin);
        await admin.GotoAsync("/review/last");
        await admin.Locator("a[data-reference=pull-request]").First.ClickAsync();
        await Assertions.Expect(admin.GetByTestId("rules-in-review")).ToBeVisibleAsync();
        await admin.Locator("section.finding a[data-reference=rule]").First.ClickAsync();
        await Assertions.Expect(admin.Locator("h1")).ToContainTextAsync("DEMO-");
        await Browser.SignOutAsync(admin);

        // The reviewer sees the result, has no "Review selected", and decides the next finding as wrong with a reason.
        var reviewer = await _browser.NewPageAsync();
        await Browser.SignInAsync(reviewer, "vera", vera);
        await Browser.ChangePasswordAsync(reviewer, vera);
        await reviewer.GotoAsync("/");
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(reviewer.GetByTestId("today")).ToHaveCountAsync(0);
        await reviewer.GotoAsync("/reporting/quality?open=1&scope=observe");
        await Assertions.Expect(reviewer.GetByTestId("quality-rules")).ToBeVisibleAsync();
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Button, new() { Name = "Start", Exact = true })).ToHaveCountAsync(0);
        await reviewer.GotoAsync("/reporting/effectiveness");
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Heading, new() { Name = "Rule effectiveness", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Button, new() { Name = "Collect statistics now" })).ToHaveCountAsync(0);
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Link, new() { Name = "Costs", Exact = true })).ToHaveCountAsync(0);
        var costs = await reviewer.GotoAsync("/reporting/costs");
        Assert.Equal(403, costs!.Status);
        var costFile = await reviewer.Context.APIRequest.GetAsync("/reporting/costs/export?format=csv");
        Assert.Equal(403, costFile.Status);
        var performance = await reviewer.GotoAsync("/reporting/performance");
        Assert.Equal(403, performance!.Status);
        var reviewResults = await reviewer.Context.APIRequest.GetAsync("/admin/reviews/export");
        Assert.Equal(403, reviewResults.Status);
        await reviewer.GotoAsync("/review");
        await Assertions.Expect(reviewer.GetByText("Add order worker")).ToBeVisibleAsync();
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Button, new() { Name = "Review selected" })).ToHaveCountAsync(0);
        await Assertions.Expect(reviewer.GetByLabel("Select 42")).ToHaveCountAsync(0);
        await reviewer.GotoAsync("/review/findings?repo=0&pr=42");
        // The bar of the pull request (change change-finding-decision-area): the rules of the review as numbers.
        await Assertions.Expect(reviewer.GetByTestId("rules-in-review")).ToContainTextAsync("Rules in this review: ");
        // No Train for a reviewer, so no rule id leads there (change add-reference-links, D6).
        await Assertions.Expect(reviewer.Locator("a[href^='/train']")).ToHaveCountAsync(0);
        var open = reviewer.GetByRole(AriaRole.Button, new() { Name = "Wrong (false positive)" });
        if (await open.CountAsync() > 0)
        {
            // One field for every decision; Wrong needs it.
            await open.First.ClickAsync();
            await Assertions.Expect(reviewer.GetByText("Say why the finding is wrong")).ToBeVisibleAsync();
            var undecided = reviewer.Locator("section.finding:not(:has([data-testid=decision]))").First;
            var field = undecided.GetByLabel(CommentName);

            // The editor of the browser: "Link" on a selected word, a preview while the text has formatting.
            await field.FillAsync("guideline");
            await field.SelectTextAsync();
            await undecided.GetByRole(AriaRole.Button, new() { Name = "Link", Exact = true }).ClickAsync();
            Assert.Equal("[guideline]()", await field.InputValueAsync());
            await field.FillAsync("The test fixture ignores this on purpose.\n- see [the guideline](https://dev.example.local/wiki/fixtures)\n- [x](javascript:alert(1)) <b>y</b>");
            await Assertions.Expect(undecided.GetByTestId("comment-preview")).ToBeVisibleAsync();
            await Assertions.Expect(undecided.GetByTestId("comment-preview").Locator("li")).ToHaveCountAsync(2);

            await open.First.ClickAsync();
            var decision = reviewer.GetByTestId("decision").Filter(new() { HasText = "wrong by vera" }).First;
            await Assertions.Expect(decision).ToContainTextAsync("The test fixture ignores this on purpose.");
            await Assertions.Expect(decision.Locator("li")).ToHaveCountAsync(2);
            await Assertions.Expect(decision.Locator("a[href='https://dev.example.local/wiki/fixtures']")).ToHaveCountAsync(1);
            await Assertions.Expect(decision.Locator("a[href^='javascript']")).ToHaveCountAsync(0);
            await Assertions.Expect(decision.Locator("b")).ToHaveCountAsync(0);
            await Assertions.Expect(decision).ToContainTextAsync("<b>y</b>");
        }

        // The preview is for signed-in members only.
        var anonymous = await _browser.NewPageAsync();
        var refused = await anonymous.Context.APIRequest.PostAsync("/review/comment-preview", new() { Form = anonymous.Context.APIRequest.CreateFormData().Set("text", "- one"), MaxRedirects = 0 });
        Assert.NotEqual(200, refused.Status);

        await Assertions.Expect(reviewer.GetByText("posted by admin").First).ToBeVisibleAsync();

        // The reviewer changes the admin's decision (decision 86): without a reason nothing changes; with one the comment
        // is answered "Withdrawn" and closed, and the finding is skipped by her.
        await reviewer.GetByText("Change decision").First.ClickAsync();
        // A posted comment is withdrawn with the text as its answer: the field says so before anything is typed.
        await Assertions.Expect(reviewer.GetByTestId("withdrawn-hint").First).ToContainTextAsync("This text goes into the pull request");
        await reviewer.GetByRole(AriaRole.Button, new() { Name = "Skip instead" }).First.ClickAsync();
        await Assertions.Expect(reviewer.GetByText("Say why you change the decision of admin")).ToBeVisibleAsync();
        await reviewer.GetByLabel("needed to change the decision of admin").First.FillAsync("Generated code, not worth a comment.");
        await reviewer.GetByRole(AriaRole.Button, new() { Name = "Skip instead" }).First.ClickAsync();
        await Assertions.Expect(reviewer.GetByText("Comment withdrawn.")).ToBeVisibleAsync();
        await Assertions.Expect(reviewer.GetByText("skipped by vera").First).ToBeVisibleAsync();

        // A problem the rule did not find becomes a bad case (change add-web-train-parity), for reviewers too; it belongs to the
        // pull request and needs a comment (change change-finding-decision-area).
        await reviewer.GetByText("Report a missed problem …").ClickAsync();
        await reviewer.GetByLabel("File", new() { Exact = true }).FillAsync("src/Orders/Worker.cs");
        await reviewer.GetByRole(AriaRole.Button, new() { Name = "Add bad case" }).ClickAsync();
        await Assertions.Expect(reviewer.GetByText("Say what the rule missed")).ToBeVisibleAsync();
        await reviewer.GetByLabel("What did the rule miss?").FillAsync("The worker swallows the exception:\n- no log");
        await reviewer.GetByRole(AriaRole.Button, new() { Name = "Add bad case" }).ClickAsync();
        await Assertions.Expect(reviewer.GetByText("Added as a case of")).ToBeVisibleAsync();

        // Without the script the text areas stay plain fields.
        var plain = await _browser.NewPageAsync(javaScript: false);
        await Browser.SignInAsync(plain, "vera", Browser.NewPassword);
        await plain.GotoAsync("/review/findings?repo=0&pr=42");
        await plain.GetByText("Report a missed problem …").ClickAsync();
        await Assertions.Expect(plain.GetByLabel("What did the rule miss?")).ToBeEditableAsync();
        await Assertions.Expect(plain.Locator(".editor-bar")).ToHaveCountAsync(0);
        await Browser.SignOutAsync(reviewer);

        // The admin again: review results between a manager and the server.
        admin = await _browser.NewPageAsync();
        await Browser.SignInAsync(admin, "admin", Browser.AdminPassword);
        await admin.GotoAsync("/project/select?name=review-demo&back=/admin/settings");
        // Review results between a manager and the server (change add-review-transfer): the download has the review of pull
        // request 42; the same file with another commit saved earlier, as a manager would export an older review, comes back as
        // "older" and goes into the history only, so the review of the current commit stays (the webhook stage relies on it).
        var results = await admin.Context.APIRequest.GetAsync("/admin/reviews/export");
        Assert.Equal(200, results.Status);
        var exported = await results.TextAsync();
        Assert.Contains("\"PullRequest\": 42", exported, StringComparison.Ordinal);
        var manager = OtherCommit().Replace(exported, "\"SourceCommit\": \"" + new string('d', 40) + "\"");
        manager = SavedTime().Replace(manager, "\"saved\": \"2001-01-01T00:00:00.0000000+00:00\"");
        await admin.GotoAsync("/admin/settings");
        await admin.GetByLabel("Review results file (.yaar-reviews)").SetInputFilesAsync(new FilePayload
        {
            Name = "manager.yaar-reviews",
            MimeType = "application/json",
            Buffer = System.Text.Encoding.UTF8.GetBytes(manager),
        });
        await admin.GetByRole(AriaRole.Button, new() { Name = "Import review results…", Exact = true }).ClickAsync();
        var preview = admin.GetByRole(AriaRole.Table, new() { Name = "Pull requests of the file" });
        await Assertions.Expect(preview).ToContainTextAsync("PR 42");
        await Assertions.Expect(preview).ToContainTextAsync("older");
        await Assertions.Expect(admin.GetByLabel("PR 42", new() { Exact = true })).Not.ToBeCheckedAsync();
        await admin.GetByLabel("PR 42", new() { Exact = true }).CheckAsync();
        await admin.GetByRole(AriaRole.Button, new() { Name = "Import chosen pull requests", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Imported 1 pull request.")).ToBeVisibleAsync();

        // Review results API for managers (change add-review-results-sync): a results key shown once, the list and one review
        // with it, nothing without it.
        await admin.GotoAsync("/admin/settings");
        await admin.GetByRole(AriaRole.Button, new() { Name = "New results key", Exact = true }).ClickAsync();
        var resultsKey = (await admin.GetByTestId("results-key").InnerTextAsync()).Trim();
        Assert.StartsWith("yaar_rk_", resultsKey, StringComparison.Ordinal);
        await Assertions.Expect(admin.GetByTestId("certificate-fingerprint")).ToBeVisibleAsync();
        var bearer = new Dictionary<string, string> { ["Authorization"] = "Bearer " + resultsKey };
        var list = await admin.Context.APIRequest.GetAsync("/api/projects/review-demo/reviews", new() { Headers = bearer });
        Assert.Equal(200, list.Status);
        Assert.Contains("\"pullRequest\":42", await list.TextAsync(), StringComparison.Ordinal);
        var one = await admin.Context.APIRequest.GetAsync("/api/projects/review-demo/reviews/42?repository=" + Uri.EscapeDataString(Code), new() { Headers = bearer });
        Assert.Equal(200, one.Status);
        Assert.Contains("yaar-reviews/1", await one.TextAsync(), StringComparison.Ordinal);
        var wrong = await admin.Context.APIRequest.GetAsync("/api/projects/review-demo/reviews",
            new() { Headers = new Dictionary<string, string> { ["Authorization"] = "Bearer yaar_rk_wrong" } });
        Assert.Equal(401, wrong.Status);
        var none = await admin.Context.APIRequest.GetAsync("/api/projects/review-demo/reviews", new() { Headers = new Dictionary<string, string> { ["Authorization"] = "" } });
        Assert.Equal(401, none.Status);
        var otherProject = await admin.Context.APIRequest.GetAsync("/api/projects/no-such-project/reviews", new() { Headers = bearer });
        Assert.Equal(404, otherProject.Status);
        await Browser.SignOutAsync(admin);
    }

    private const string CommentName = "Comment on your decision – Post, Wrong or Skip";

    [GeneratedRegex("\"SourceCommit\": \"[0-9a-f]+\"")]
    private static partial Regex OtherCommit();

    [GeneratedRegex("\"saved\": \"[^\"]+\"")]
    private static partial Regex SavedTime();

    [GeneratedRegex("/jobs$")]
    private static partial Regex JobsUrl();

    [GeneratedRegex("^(done|failed)$")]
    private static partial Regex Done();
}
