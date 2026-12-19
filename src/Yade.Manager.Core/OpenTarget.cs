namespace Yade.Manager.Core;

/// <summary>What <see cref="IShell.OpenUrl"/> gets: a link or a path.</summary>
public static class OpenTarget
{
    /// <summary>True for a link such as <c>https://…</c> or <c>opencode://…</c>; false for a file or folder. The manager took
    /// every target without "http" for a folder and tried to create it, so OpenCode Desktop never opened (19.12.2026).</summary>
    public static bool IsLink(string target)
    {
        ArgumentNullException.ThrowIfNull(target);
        // A drive ("C:\…") is one letter, a network path has no scheme.
        var end = target.IndexOf("://", StringComparison.Ordinal);
        return end > 1 && target.AsSpan(0, end).IndexOfAnyExceptInRange('a', 'z') < 0;
    }
}
