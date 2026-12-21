using Microsoft.Playwright;

namespace Yaar.Web.EndToEnd;

/// <summary>Chromium against the server at <c>YAAR_WEB_URL</c>. <c>YAAR_WEB_E2E_STAGE</c> says which run this is: "first"
/// on a fresh volume, "restart" after the container was restarted, "screenshots" for the pictures of the manual. The
/// self-signed test certificate is accepted only here.</summary>
public sealed class Browser : IAsyncDisposable
{
    public const string AdminPassword = "Admin-Passw0rd-e2e";
    public const string NewPassword = "Own-Passw0rd-e2e";

    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public static string? Url => Environment.GetEnvironmentVariable("YAAR_WEB_URL");

    public static string Stage => Environment.GetEnvironmentVariable("YAAR_WEB_E2E_STAGE") ?? "first";

    /// <summary>Skips the test unless the container runs and this is the named stage.</summary>
    public static void RequireStage(string stage)
    {
        Assert.SkipWhen(string.IsNullOrEmpty(Url), "YAAR_WEB_URL is not set; the end-to-end tests run in the CI job \"Web end-to-end (Linux)\".");
        Assert.SkipUnless(Stage == stage, $"This test runs in stage {stage}.");
    }

    /// <summary>A fresh browser context: no cookies, nobody signed in.</summary>
    public Task<IPage> NewPageAsync(bool javaScript = true) =>
        NewPageAsync(new BrowserNewContextOptions { IgnoreHTTPSErrors = true, BaseURL = Url, JavaScriptEnabled = javaScript });

    /// <summary>A fresh browser context for the pictures of the manual: 1280 × 800 at twice the size, as the pictures of
    /// the manager.</summary>
    public Task<IPage> NewScreenshotPageAsync() =>
        NewPageAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true,
            BaseURL = Url,
            ViewportSize = new ViewportSize { Width = 1280, Height = 800 },
            DeviceScaleFactor = 2,
            ColorScheme = ColorScheme.Dark,
        });

    private async Task<IPage> NewPageAsync(BrowserNewContextOptions options)
    {
        _playwright ??= await Playwright.CreateAsync();
        _browser ??= await _playwright.Chromium.LaunchAsync();
        var context = await _browser.NewContextAsync(options);
        context.SetDefaultTimeout(20_000);
        return await context.NewPageAsync();
    }

    /// <summary>Every style sheet and script of the page arrives with content, and the style is applied. The pages render on the
    /// server and work without them, so without this check an image that serves them empty passes every other test.</summary>
    public static async Task ExpectStylesAndScriptsAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var files = await page.EvaluateAsync<string[]>(
            "() => [...document.querySelectorAll('link[rel=stylesheet][href], script[src]')].map(e => e.href || e.src)");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var response = await page.APIRequest.GetAsync(file);
            Assert.True(response.Ok, $"{file}: HTTP {response.Status}");
            Assert.True((await response.BodyAsync()).Length > 0, $"{file} is empty");
        }

        await Assertions.Expect(page.Locator("body")).ToHaveCSSAsync("font-size", "14px");
    }

    public static async Task SignInAsync(IPage page, string user, string password)
    {
        ArgumentNullException.ThrowIfNull(page);
        await page.GotoAsync("/login");
        await page.GetByLabel("User name", new() { Exact = true }).FillAsync(user);
        await page.GetByLabel("Password", new() { Exact = true }).FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
    }

    public static async Task SignOutAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        await page.GotoAsync("/account");
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign out", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Sign in", Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>Changes a one-time password to <see cref="NewPassword"/>.</summary>
    public static async Task ChangePasswordAsync(IPage page, string current)
    {
        ArgumentNullException.ThrowIfNull(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Change password", Exact = true })).ToBeVisibleAsync();
        await page.GetByLabel("Current password", new() { Exact = true }).FillAsync(current);
        await page.GetByLabel("New password", new() { Exact = true }).FillAsync(NewPassword);
        await page.GetByLabel("Repeat new password", new() { Exact = true }).FillAsync(NewPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Save password", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();
    }

    public static ILocator RailLink(IPage page, string name) =>
        page.GetByRole(AriaRole.Navigation, new() { Name = "Main" }).GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }
}
