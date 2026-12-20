using Yaar.Web.Components.Layout;

namespace Yaar.Web.Tests;

/// <summary>The page shows the full version of the release (change publish-web-image, D8).</summary>
public class ShellVersionTests
{
    [Theory]
    [InlineData("0.1.0-rc11+abc", "0.1.0-rc11")]
    [InlineData("0.1.0-rc11", "0.1.0-rc11")]
    [InlineData("0.1.0+3b37958", "0.1.0")]
    [InlineData("0.0.0-dev+314a655", "0.0.0-dev")]
    [InlineData(null, "0.0.0")]
    [InlineData("", "0.0.0")]
    public void A_release_candidate_stays_visible_as_such(string? informational, string shown)
    {
        Assert.Equal(shown, Shell.DisplayVersion(informational));
    }
}
