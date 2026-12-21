using Microsoft.Playwright;

namespace Yaar.Web.EndToEnd;

/// <summary>The pictures of the pages that only YAAR Web has (change add-web-screenshots), for chapter 16 of the manual:
/// first start, sign-in, accounts and roles, members, project settings and certificate. Stage "screenshots" of the
/// workflow "Screenshots", on a fresh data folder with synthetic data only; the pictures go to the folder in
/// <c>YAAR_WEB_SCREENSHOTS</c>.</summary>
public sealed class ScreenshotTests : IAsyncDisposable
{
    private const string Rules = "https://devops.example.local/DefaultCollection/Demo/_git/rules";
    private const string Code = "https://devops.example.local/DefaultCollection/Demo/_git/app";

    private readonly Browser _browser = new();

    private static string Folder => Environment.GetEnvironmentVariable("YAAR_WEB_SCREENSHOTS") ?? "";

    public ValueTask DisposeAsync() => _browser.DisposeAsync();

    [Fact]
    public async Task Pages_of_the_web_client()
    {
        Browser.RequireStage("screenshots");
        Assert.False(string.IsNullOrEmpty(Folder), "YAAR_WEB_SCREENSHOTS is not set.");
        Directory.CreateDirectory(Folder);

        // First start.
        var admin = await _browser.NewScreenshotPageAsync();
        await admin.GotoAsync("/setup");
        await admin.GetByLabel("User name", new() { Exact = true }).FillAsync("admin");
        await admin.GetByLabel("Display name", new() { Exact = true }).FillAsync("Ada Admin");
        await admin.GetByLabel("Password", new() { Exact = true }).FillAsync(Browser.AdminPassword);
        await admin.GetByLabel("Repeat password", new() { Exact = true }).FillAsync(Browser.AdminPassword);
        await ShotAsync(admin, "web-first-start.png");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Create server admin and sign in" }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();

        // The project demo with example addresses; nothing is contacted.
        await admin.GotoAsync("/admin/projects");
        await admin.GetByLabel("Name", new() { Exact = true }).FillAsync("demo");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Add project", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Settings", Exact = true })).ToBeVisibleAsync();
        await admin.GetByLabel("Technical user").FillAsync("svc-yaar-demo");
        await admin.GetByLabel("Access token (PAT)").FillAsync("example-token");
        await admin.GetByLabel("Rules repository").FillAsync(Rules);
        await admin.GetByLabel("Code repositories, one address per line").FillAsync(Code);
        await admin.GetByLabel("Endpoint", new() { Exact = true }).FillAsync("https://llm.example.local/v1");
        await admin.GetByLabel("API key of this project").FillAsync("example-key");
        await admin.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(admin.GetByText("Settings saved.")).ToBeVisibleAsync();
        await admin.GotoAsync("/admin/settings");
        await Assertions.Expect(admin.GetByText("API key of this project · stored")).ToBeVisibleAsync();
        await ShotAsync(admin, "web-project-settings.png", fullPage: true);

        // Accounts with one-time passwords.
        var rita = await CreateUserAsync(admin, "rita", "Rita Reviewer", "Reviewer");
        var paul = await CreateUserAsync(admin, "paul", "Paul Project", "Project admin");
        await ShotAsync(admin, "web-user-new.png");
        await admin.GotoAsync("/admin/users");
        await Assertions.Expect(admin.Locator("tbody").GetByText("paul", new() { Exact = true })).ToBeVisibleAsync();
        await ShotAsync(admin, "web-users.png");

        await admin.GotoAsync("/admin/certificate");
        await Assertions.Expect(admin.GetByRole(AriaRole.Heading, new() { Name = "Certificate", Exact = true })).ToBeVisibleAsync();
        await ShotAsync(admin, "web-certificate.png", fullPage: true);
        await Browser.SignOutAsync(admin);

        // A reviewer signs in the first time: own password first, then her project without Train and Admin.
        var reviewer = await _browser.NewScreenshotPageAsync();
        await reviewer.GotoAsync("/login");
        await reviewer.GetByLabel("User name", new() { Exact = true }).FillAsync("rita");
        await ShotAsync(reviewer, "web-sign-in.png");
        await reviewer.GetByLabel("Password", new() { Exact = true }).FillAsync(rita);
        await reviewer.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Heading, new() { Name = "Change password", Exact = true })).ToBeVisibleAsync();
        await reviewer.GetByLabel("Current password", new() { Exact = true }).FillAsync(rita);
        await reviewer.GetByLabel("New password", new() { Exact = true }).FillAsync(Browser.NewPassword);
        await reviewer.GetByLabel("Repeat new password", new() { Exact = true }).FillAsync(Browser.NewPassword);
        await ShotAsync(reviewer, "web-change-password.png");
        await reviewer.GetByRole(AriaRole.Button, new() { Name = "Save password", Exact = true }).ClickAsync();
        await Assertions.Expect(reviewer.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(Browser.RailLink(reviewer, "Admin")).ToHaveCountAsync(0);
        await ShotAsync(reviewer, "web-reviewer.png");

        // The project admin adds a reviewer to his project.
        var projectAdmin = await _browser.NewScreenshotPageAsync();
        await Browser.SignInAsync(projectAdmin, "paul", paul);
        await Browser.ChangePasswordAsync(projectAdmin, paul);
        await projectAdmin.GotoAsync("/admin/members");
        await projectAdmin.GetByLabel("User name", new() { Exact = true }).FillAsync("rob");
        await projectAdmin.GetByLabel("Display name, if new").FillAsync("Rob Reviewer");
        await projectAdmin.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
        await Assertions.Expect(projectAdmin.GetByTestId("one-time-password")).ToBeVisibleAsync();
        await ShotAsync(projectAdmin, "web-members.png", fullPage: true);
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

    private static async Task ShotAsync(IPage page, string name, bool fullPage = false)
    {
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Join(Folder, name), FullPage = fullPage });
    }
}
