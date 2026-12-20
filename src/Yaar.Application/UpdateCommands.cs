namespace Yaar.Application;

/// <summary>One step of the update with its command to copy.</summary>
public sealed record UpdateStep(string Title, string Command);

/// <summary>The update commands in the order of the manual, chapter 16 "Update" (change add-web-update-notice, D3): download the
/// Compose file of the new version, stop the old one, back up the volume while YAAR Web is stopped, start the new one. Below
/// them the way without access to <c>ghcr.io</c>. Never <c>down -v</c>: it deletes the volume.</summary>
public static class UpdateCommands
{
    /// <summary>The volume of a release's Compose file: project <c>yaar</c>, volume <c>yaar-data</c>.</summary>
    public const string Volume = "yaar_yaar-data";

    private const string Download = "https://github.com/trosinde/yaar/releases/download";

    public static IReadOnlyList<UpdateStep> Steps(string running, ReleaseInfo release)
    {
        ArgumentNullException.ThrowIfNull(release);
        var next = release.Version;
        return
        [
            new("Download the Compose file of the new version", $"curl -fLO {Download}/{release.Tag}/yaar-web-{next}-compose.yml"),
            new("Stop the old version (never add -v)", $"docker compose -f yaar-web-{running}-compose.yml down"),
            new("Back up the volume while YAAR Web is stopped",
                $"docker run --rm -v {Volume}:/data -v \"$PWD\":/backup alpine tar czf /backup/yaar-data.tar.gz -C /data ."),
            new("Start the new version", $"docker compose -f yaar-web-{next}-compose.yml up -d"),
        ];
    }

    /// <summary>Without access to <c>ghcr.io</c>: image file and checksums, check, load, and the name of the image for <c>.env</c>.</summary>
    public static IReadOnlyList<UpdateStep> WithoutRegistry(ReleaseInfo release)
    {
        ArgumentNullException.ThrowIfNull(release);
        var next = release.Version;
        return
        [
            new("Download the image file and the checksums",
                $"curl -fLO {Download}/{release.Tag}/yaar-web-{next}-image.tar.gz\ncurl -fLO {Download}/{release.Tag}/SHA256SUMS.txt"),
            new("Check the files", "sha256sum --ignore-missing -c SHA256SUMS.txt"),
            new("Load the image", $"docker load -i yaar-web-{next}-image.tar.gz"),
            new("Line in .env", $"YAAR_WEB_IMAGE=ghcr.io/trosinde/yaar-web:{next}"),
        ];
    }
}
