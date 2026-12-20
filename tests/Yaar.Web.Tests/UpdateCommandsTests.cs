using Yaar.Application;

namespace Yaar.Web.Tests;

/// <summary>The update commands of the card (change add-web-update-notice, D3): real versions, backup after <c>down</c> and before
/// <c>up -d</c>, never <c>down -v</c>.</summary>
public sealed class UpdateCommandsTests
{
    private static readonly ReleaseInfo _release = new("0.1.0-rc14", "v0.1.0-rc14", null, "");

    [Fact]
    public void Backup_after_down_of_the_old_and_before_up_of_the_new_version()
    {
        var commands = UpdateCommands.Steps("0.1.0-rc13", _release).Select(s => s.Command).ToList();

        Assert.Equal(4, commands.Count);
        Assert.Equal("curl -fLO https://github.com/trosinde/yaar/releases/download/v0.1.0-rc14/yaar-web-0.1.0-rc14-compose.yml", commands[0]);
        Assert.Equal("docker compose -f yaar-web-0.1.0-rc13-compose.yml down", commands[1]);
        Assert.Contains("-v yaar_yaar-data:/data", commands[2], StringComparison.Ordinal);
        Assert.Contains("tar czf /backup/yaar-data.tar.gz", commands[2], StringComparison.Ordinal);
        Assert.Equal("docker compose -f yaar-web-0.1.0-rc14-compose.yml up -d", commands[3]);
    }

    [Fact]
    public void Without_the_registry_image_file_checksums_load_and_env_line()
    {
        var commands = string.Join('\n', UpdateCommands.WithoutRegistry(_release).Select(s => s.Command));

        Assert.Contains("releases/download/v0.1.0-rc14/yaar-web-0.1.0-rc14-image.tar.gz", commands, StringComparison.Ordinal);
        Assert.Contains("releases/download/v0.1.0-rc14/SHA256SUMS.txt", commands, StringComparison.Ordinal);
        Assert.Contains("sha256sum --ignore-missing -c SHA256SUMS.txt", commands, StringComparison.Ordinal);
        Assert.Contains("docker load -i yaar-web-0.1.0-rc14-image.tar.gz", commands, StringComparison.Ordinal);
        Assert.Contains("YAAR_WEB_IMAGE=ghcr.io/trosinde/yaar-web:0.1.0-rc14", commands, StringComparison.Ordinal);
    }

    [Fact]
    public void Never_down_with_volumes()
    {
        var all = UpdateCommands.Steps("0.1.0-rc13", _release).Concat(UpdateCommands.WithoutRegistry(_release)).Select(s => s.Command);

        Assert.DoesNotContain(all, c => c.Contains("down -v", StringComparison.Ordinal) || c.Contains("--volumes", StringComparison.Ordinal));
    }
}
