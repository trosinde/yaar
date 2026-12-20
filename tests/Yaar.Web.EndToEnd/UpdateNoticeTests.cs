using Microsoft.Playwright;

namespace Yaar.Web.EndToEnd;

/// <summary>The update notice (change add-web-update-notice) against the fake releases: the test image runs 0.0.0-dev, the fake
/// offers 0.1.0-rc14. Server admins see it in the status bar and on Admin › Server with the commands; nobody else sees it.</summary>
public sealed class UpdateNoticeTests : IAsyncDisposable
{
    private readonly Browser _browser = new();

    public ValueTask DisposeAsync() => _browser.DisposeAsync();

    [Fact]
    public async Task Server_admins_see_a_newer_release_and_others_do_not()
    {
        Browser.RequireStage("webhook");
        var admin = await _browser.NewPageAsync();
        await Browser.SignInAsync(admin, "admin", Browser.AdminPassword);

        // The first check runs one minute after the start of the container.
        var update = admin.Locator("footer.status").GetByText("Update: 0.1.0-rc14");
        for (var i = 0; i < 30 && await update.CountAsync() == 0; i++)
        {
            await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
            await admin.GotoAsync("/admin");
        }

        await Assertions.Expect(update).ToBeVisibleAsync();
        await admin.GotoAsync("/admin");
        var card = admin.GetByRole(AriaRole.Region, new() { Name = "Update available" });
        await Assertions.Expect(card.GetByRole(AriaRole.Heading, new() { Name = "Update available" })).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByText("docker compose -f yaar-web-0.1.0-rc14-compose.yml up -d")).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByText("docker load -i yaar-web-0.1.0-rc14-image.tar.gz")).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = "Copy: Start the new version" })).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByText(new System.Text.RegularExpressions.Regex("^Checked "))).ToBeVisibleAsync();
        Assert.DoesNotContain("down -v", await card.InnerTextAsync(), StringComparison.Ordinal);

        foreach (var user in new[] { "paul", "rita" })
        {
            var other = await _browser.NewPageAsync();
            await Browser.SignInAsync(other, user, Browser.NewPassword);
            await Assertions.Expect(other.GetByRole(AriaRole.Heading, new() { Name = "To do", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(other.Locator("footer.status").GetByText("Update:")).ToHaveCountAsync(0);
        }
    }

    [Fact]
    public async Task After_a_restart_the_notice_is_still_there()
    {
        Browser.RequireStage("restart");
        var admin = await _browser.NewPageAsync();
        await Browser.SignInAsync(admin, "admin", Browser.AdminPassword);

        await Assertions.Expect(admin.Locator("footer.status").GetByText("Update: 0.1.0-rc14")).ToBeVisibleAsync();
    }
}
