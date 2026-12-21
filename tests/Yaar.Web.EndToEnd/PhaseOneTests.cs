using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Yaar.Web.EndToEnd;

/// <summary>The acceptance of phase 1 (concept section 3) in the browser, on a fresh volume: first start, a project with
/// its own secrets, users with one-time passwords, what each role sees, the start-review rule in the navigation.</summary>
public sealed partial class PhaseOneTests : IAsyncDisposable
{
    private readonly Browser _browser = new();

    public ValueTask DisposeAsync() => _browser.DisposeAsync();

    [Fact]
    public async Task First_start_project_users_and_roles()
    {
        Browser.RequireStage("first");
        var admin = await _browser.NewPageAsync();

        // First start: every page leads to the setup; the account becomes server admin.
        await admin.GotoAsync("/admin/users");
        await Assertions.Expect(admin).ToHaveURLAsync(SetupUrl());
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Create the first server admin" })).ToBeVisibleAsync();
        await Browser.ExpectStylesAndScriptsAsync(admin);
        await admin.GetByLabel("User name", new() { Exact = true }).FillAsync("admin");
        await admin.GetByLabel("Display name", new() { Exact = true }).FillAsync("Ada Admin");
        await admin.GetByLabel("Password", new() { Exact = true }).FillAsync(Browser.AdminPassword);
        await admin.GetByLabel("Repeat password", new() { Exact = true }).FillAsync(Browser.AdminPassword);
        await admin.GetByRole(AriaRole.Button, new() { Name = "Create server admin and sign in" }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(Browser.RailLink(admin, "Admin")).ToBeVisibleAsync();
        await Assertions.Expect(Browser.RailLink(admin, "Train")).ToBeVisibleAsync();

        await admin.GotoAsync("/setup");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Page not found" })).ToBeVisibleAsync();

        // A project with its own token and key; both are stored and never shown again.
        await admin.GotoAsync("/admin/projects");
        await admin.GetByLabel("Name", new() { Exact = true }).FillAsync("demo");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Add project", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Settings", Exact = true })).ToBeVisibleAsync();
        await admin.GetByLabel("Technical user").FillAsync("svc-yaar-demo");
        await admin.GetByLabel("Access token (PAT)").FillAsync("pat-e2e-123");
        await admin.GetByLabel("Rules repository").FillAsync("https://dev.example.local/org/demo/_git/rules");
        await admin.GetByLabel("Code repositories, one address per line").FillAsync("https://dev.example.local/org/demo/_git/code");
        await admin.GetByLabel("Endpoint", new() { Exact = true }).FillAsync("https://llm.example.local/v1");
        await admin.GetByLabel("API key of this project").FillAsync("key-e2e-456");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Settings saved.")).ToBeVisibleAsync();
        await admin.GotoAsync("/admin/settings");
        var settings = await admin.ContentAsync();
        Assert.DoesNotContain("pat-e2e-123", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("key-e2e-456", settings, StringComparison.Ordinal);
        await Assertions.Expect(admin.GetByText("Access token (PAT) · stored")).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByText("API key of this project · stored")).ToBeVisibleAsync();

        // The connection test runs with the project's secrets; the example hosts do not exist, so it reports problems.
        await admin.GetByRole(AriaRole.Button, new() { Name = "Test connection", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Connection test" })).ToBeVisibleAsync(new() { Timeout = 60_000 });
        await Assertions.Expect(admin.GetByText("failed:").First).ToBeVisibleAsync();

        // Users with one-time passwords: a reviewer and a project admin of demo.
        var rita = await CreateUserAsync(admin, "rita", "Rita Reviewer", "Reviewer");
        var paul = await CreateUserAsync(admin, "paul", "Paul Project", "Project admin");
        await Browser.SignOutAsync(admin);

        // Reviewer: must change the one-time password first, then sees only her project, no Train, no Admin, no access to
        // admin pages; reviews start only by schedule or webhook.
        var reviewer = await _browser.NewPageAsync();
        await Browser.SignInAsync(reviewer, "rita", rita);
        await Assertions.Expect(reviewer).ToHaveURLAsync(PasswordUrl());
        await reviewer.GotoAsync("/review");
        await Assertions.Expect(reviewer).ToHaveURLAsync(PasswordUrl());
        await Browser.ChangePasswordAsync(reviewer, rita);
        await Assertions.Expect(Browser.RailLink(reviewer, "Review")).ToBeVisibleAsync();
        await Assertions.Expect(Browser.RailLink(reviewer, "Train")).ToHaveCountAsync(0);
        await Assertions.Expect(Browser.RailLink(reviewer, "Admin")).ToHaveCountAsync(0);
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Button, new() { Name = "Project: demo" })).ToBeVisibleAsync();
        await Assertions.Expect(reviewer.GetByText("Reviews start by schedule or webhook; you go through their findings.")).ToBeVisibleAsync();
        await reviewer.GotoAsync("/admin/users");
        await Assertions.Expect(reviewer.GetByText("You have no access to this page.")).ToBeVisibleAsync();
        await reviewer.GotoAsync("/train");
        await Assertions.Expect(reviewer.GetByText("You have no access to this page.")).ToBeVisibleAsync();
        await reviewer.GotoAsync("/admin/settings");
        await Assertions.Expect(reviewer.GetByText("You have no access to this page.")).ToBeVisibleAsync();
        await Browser.SignOutAsync(reviewer);

        // Wrong password: one sentence, nothing else.
        await Browser.SignInAsync(reviewer, "rita", "Wrong-Passw0rd-1");
        await Assertions.Expect(reviewer.GetByText("User name or password is wrong.")).ToBeVisibleAsync();

        // Project admin: Train and Admin, members of his own project only, creates a reviewer, no server pages.
        var projectAdmin = await _browser.NewPageAsync();
        await Browser.SignInAsync(projectAdmin, "paul", paul);
        await Browser.ChangePasswordAsync(projectAdmin, paul);
        await Assertions.Expect(Browser.RailLink(projectAdmin, "Train")).ToBeVisibleAsync();
        await Assertions.Expect(Browser.RailLink(projectAdmin, "Admin")).ToBeVisibleAsync();
        await Assertions.Expect(projectAdmin.GetByText("As admin of this project you can also start a review by hand there.")).ToBeVisibleAsync();
        await projectAdmin.GotoAsync("/admin/members");
        await Assertions.Expect(projectAdmin.GetByRole(AriaRole.Heading, new() { Name = "Members", Exact = true })).ToBeVisibleAsync();
        await projectAdmin.GetByLabel("User name", new() { Exact = true }).FillAsync("rob");
        await projectAdmin.GetByLabel("Display name, if new").FillAsync("Rob Reviewer");
        await projectAdmin.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
        await Assertions.Expect(projectAdmin.GetByText("rob created and added to demo as Reviewer.")).ToBeVisibleAsync();
        await Assertions.Expect(projectAdmin.GetByTestId("one-time-password")).ToBeVisibleAsync();
        Assert.DoesNotContain("Server admin", await projectAdmin.Locator("main").InnerTextAsync(), StringComparison.Ordinal);
        await projectAdmin.GotoAsync("/admin/users");
        await Assertions.Expect(projectAdmin.GetByText("You have no access to this page.")).ToBeVisibleAsync();
        await projectAdmin.GotoAsync("/admin/projects");
        await Assertions.Expect(projectAdmin.GetByText("You have no access to this page.")).ToBeVisibleAsync();
        await Browser.SignOutAsync(projectAdmin);
    }

    [Fact]
    public async Task After_a_restart_users_projects_and_secrets_are_still_there()
    {
        Browser.RequireStage("restart");
        var admin = await _browser.NewPageAsync();

        await Browser.SignInAsync(admin, "admin", Browser.AdminPassword);
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();
        await admin.GotoAsync("/admin/users");
        foreach (var name in new[] { "admin", "paul", "rita", "rob" })
        {
            await Assertions.Expect(admin.Locator("tbody").GetByText(name, new() { Exact = true })).ToBeVisibleAsync();
        }

        await admin.GotoAsync("/project/select?name=demo&back=/admin/settings");
        await Assertions.Expect(admin.GetByText("Access token (PAT) · stored")).ToBeVisibleAsync();
        await Assertions.Expect(admin.GetByText("API key of this project · stored")).ToBeVisibleAsync();

        var reviewer = await _browser.NewPageAsync();
        await Browser.SignInAsync(reviewer, "rita", Browser.NewPassword);
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();
    }

    private static async Task<string> CreateUserAsync(IPage admin, string name, string display, string role)
    {
        await admin.GotoAsync("/admin/users/new");
        await admin.GetByLabel("User name", new() { Exact = true }).FillAsync(name);
        await admin.GetByLabel("Display name", new() { Exact = true }).FillAsync(display);
        await admin.GetByLabel("Role in demo").SelectOptionAsync(new SelectOptionValue { Label = role });
        await admin.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }).ClickAsync();
        var password = admin.GetByTestId("one-time-password");
        await Assertions.Expect(password).ToBeVisibleAsync();
        return (await password.InnerTextAsync()).Trim();
    }

    [GeneratedRegex("/setup$")]
    private static partial Regex SetupUrl();

    [GeneratedRegex("/account/password$")]
    private static partial Regex PasswordUrl();
}
