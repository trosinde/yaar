using System.Globalization;
using Yaar.Core.Cache;

namespace Yaar.Core.Gym;

/// <summary>A branch YAAR pushed with files for the rule branch.</summary>
public sealed record PublishedBranch(string Branch, IReadOnlyList<string> Files);

/// <summary>Puts files of a rule folder (gym results, a released rule) on a new branch <c>yaar-gym/…</c> based on the
/// rule branch, in a clone of its own below the statistics folder, so the user's rule folder, its unpushed commits and
/// its uncommitted edits stay untouched (change add-direct-push, design D2). Opening the pull request is the caller's.</summary>
public sealed class RulePublisher(GitRunner git, string statsFolder)
{
    public const string Prefix = "yaar-gym/";

    /// <summary>Copies <paramref name="relativeFiles"/> from <paramref name="root"/> onto a new branch from
    /// <c>origin/&lt;ruleBranch&gt;</c>, commits them with <paramref name="message"/> and pushes the branch. Files that are
    /// missing locally or already on the rule branch with the same content are left out; null when none is left.
    /// <paramref name="removed"/> are deleted on the branch, where they exist (change add-shared-triage: a test case taken
    /// back).</summary>
    public PublishedBranch? Push(string root, string remoteUrl, string ruleBranch, IReadOnlyList<string> relativeFiles, string message, DateTimeOffset now,
        IReadOnlyList<string>? removed = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(remoteUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleBranch);
        ArgumentNullException.ThrowIfNull(relativeFiles);
        var clone = Prepare(remoteUrl);
        var remoteRef = "refs/remotes/origin/" + ruleBranch;
        var fetch = git.Run(clone, "fetch", "--quiet", "--no-tags", "--depth", "1", "origin", "+refs/heads/" + ruleBranch + ":" + remoteRef);
        if (!fetch.Succeeded)
        {
            throw new InvalidOperationException($"rule branch '{ruleBranch}' not reachable: " + FirstLine(fetch.Error));
        }

        git.Check(clone, "checkout", "--quiet", "--force", "-B", "yaar-publish", remoteRef);
        git.Check(clone, "clean", "--quiet", "-d", "-x", "--force");
        var added = new List<string>();
        foreach (var relative in relativeFiles.Select(f => f.Replace('\\', '/')).Distinct(StringComparer.Ordinal))
        {
            if (relative.StartsWith('/') || relative.Split('/').Contains(".."))
            {
                throw new ArgumentException($"not a path inside the rule folder: {relative}", nameof(relativeFiles));
            }

            var source = Path.Join(root, relative);
            if (!File.Exists(source))
            {
                continue;
            }

            var target = Path.Join(clone, relative);
            var bytes = File.ReadAllBytes(source);
            if (File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(bytes))
            {
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, bytes);
            added.Add(relative);
        }

        foreach (var relative in (removed ?? Array.Empty<string>()).Select(f => f.Replace('\\', '/')).Distinct(StringComparer.Ordinal))
        {
            if (relative.StartsWith('/') || relative.Split('/').Contains(".."))
            {
                throw new ArgumentException($"not a path inside the rule folder: {relative}", nameof(removed));
            }

            if (File.Exists(Path.Join(clone, relative)))
            {
                git.Check(clone, "rm", "--quiet", "--", relative);
                added.Add(relative);
            }
        }

        if (added.Count == 0)
        {
            return null;
        }

        // Line endings: git normalises on add (core.autocrlf), so a file that only differs in line endings is no change.
        var present = added.Where(a => File.Exists(Path.Join(clone, a))).ToList();
        if (present.Count > 0)
        {
            git.Check(clone, ["add", "--", .. present]);
        }

        var staged = git.Run(clone, "diff", "--cached", "--name-only").Output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (staged.Length == 0)
        {
            return null;
        }

        added = [.. added.Where(a => staged.Contains(a, StringComparer.Ordinal))];
        var branch = Prefix + now.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-"
            + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..6];
        git.Check(clone, [.. Identity(clone), "-c", "commit.gpgsign=false", "commit", "--quiet", "-m", message]);
        var push = git.Run(clone, "push", "--quiet", "origin", "HEAD:refs/heads/" + branch);
        if (!push.Succeeded)
        {
            throw new InvalidOperationException($"push of branch '{branch}' refused (rights to create branches?): " + FirstLine(push.Error));
        }

        return new PublishedBranch(branch, added);
    }

    /// <summary>The clone for <paramref name="url"/>, created on first use with only <c>origin</c>.</summary>
    private string Prepare(string url)
    {
        var uri = RepoCache.ParseUrl(url);
        var clone = Path.Join(statsFolder, "publish", CacheLayout.Key(uri));
        if (!Directory.Exists(Path.Join(clone, ".git")))
        {
            Directory.CreateDirectory(clone);
            git.Check(clone, "init", "--quiet");
            git.Check(clone, "remote", "add", "origin", url);
        }
        else if (git.Run(clone, "remote", "get-url", "origin").Output != url)
        {
            git.Check(clone, "remote", "set-url", "origin", url);
        }

        return clone;
    }

    /// <summary>The user's git identity, or <c>YAAR &lt;yaar@localhost&gt;</c> for this commit when git has none.</summary>
    private string[] Identity(string clone) =>
        git.Run(clone, "config", "user.email").Output.Length > 0 && git.Run(clone, "config", "user.name").Output.Length > 0
            ? []
            : ["-c", "user.name=YAAR", "-c", "user.email=yaar@localhost"];

    private static string FirstLine(string text)
    {
        var line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return string.IsNullOrEmpty(line) ? "no message from git" : line;
    }
}
