using System.Globalization;
using Yaar.Core.Cache;

namespace Yaar.Core.Stats;

/// <summary>Result of <see cref="StatsBranch.Collect"/>: records now on the branch (new or already there) and the
/// number of new ones.</summary>
public sealed record CollectResult(IReadOnlyList<UsageRecord> Stored, int Added);

/// <summary>A file on the branch: its path from the branch root (with <c>/</c>) and its text.</summary>
public sealed record BranchFile(string Path, string Text);

/// <summary>The branch <c>yaar-stats</c> of a rule repository, written and read through a clone of its own below the
/// statistics folder, so the rule branch and the user's working copy stay untouched (change add-rule-usage-stats,
/// design D3).</summary>
public sealed class StatsBranch(GitRunner git, string statsFolder)
{
    public const string Branch = "yaar-stats";
    private const string RemoteRef = "refs/remotes/origin/" + Branch;
    private const int Attempts = 3;

    /// <summary>Stores the records on the branch, one file each, and pushes. A record already on the branch is not
    /// stored again. A failed push is tried again on top of the branch's new state, at most three times.</summary>
    public CollectResult Collect(string url, IReadOnlyList<UsageRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var added = Store(url, "records", [.. records.Select(r => new BranchFile(r.BranchPath, r.ToJson()))],
            n => string.Create(CultureInfo.InvariantCulture, $"yaar stats: {n} records"));
        return new CollectResult(records, added);
    }

    /// <summary>Stores <paramref name="files"/> below <paramref name="folder"/> of the branch and pushes; returns how many
    /// were new. A file already on the branch is never changed, so two people storing at the same time cannot conflict
    /// (change add-shared-triage, design D2). A failed push is tried again on top of the branch's new state, at most three
    /// times; <paramref name="message"/> gets the number of new files.</summary>
    public int Store(string url, string folder, IReadOnlyList<BranchFile> files, Func<int, string> message)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        using var only = Hold(url);
        var clone = Prepare(url);
        for (var attempt = 1; ; attempt++)
        {
            var remote = Fetch(clone);
            CheckOut(clone, remote);
            var added = 0;
            foreach (var entry in files)
            {
                var file = Path.Join(clone, entry.Path);
                if (File.Exists(file))
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, entry.Text);
                added++;
            }

            if (added == 0)
            {
                return 0;
            }

            git.Check(clone, "add", "--all", "--", folder);
            git.Check(clone, [.. Identity(clone), "-c", "commit.gpgsign=false", "commit", "--quiet", "-m", message(added)]);
            var push = git.Run(clone, "push", "--quiet", "origin", "HEAD:refs/heads/" + Branch);
            if (push.Succeeded)
            {
                return added;
            }

            // Usually someone else pushed in between: start again from their state (files are new, so this cannot
            // conflict). A lasting problem, such as missing rights, ends after the last attempt.
            if (attempt == Attempts)
            {
                throw new InvalidOperationException("push to " + Branch + " failed: " + LastLine(push.Error));
            }
        }
    }

    /// <summary>All records on the branch; empty when the branch does not exist yet. Unreadable files are reported in
    /// <paramref name="problems"/>.</summary>
    public IReadOnlyList<UsageRecord> Read(string url, ICollection<string>? problems = null)
    {
        var records = new List<UsageRecord>();
        foreach (var file in ReadFolder(url, "records"))
        {
            try
            {
                records.Add(UsageRecord.Parse(file.Text, file.Path));
            }
            catch (InvalidOperationException ex)
            {
                problems?.Add(ex.Message);
            }
        }

        return records;
    }

    /// <summary>The JSON files below <paramref name="folder"/> of the branch, ordered by path; empty when the branch or the
    /// folder does not exist yet.</summary>
    public IReadOnlyList<BranchFile> ReadFolder(string url, string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        using var only = Hold(url);
        var clone = Prepare(url);
        if (!Fetch(clone))
        {
            return [];
        }

        CheckOut(clone, remote: true);
        var root = Path.Join(clone, folder);
        if (!Directory.Exists(root))
        {
            return [];
        }

        return [.. Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories)
            .Select(f => new BranchFile(Path.GetRelativePath(clone, f).Replace('\\', '/'), File.ReadAllText(f)))
            .OrderBy(f => f.Path, StringComparer.Ordinal)];
    }

    /// <summary>One process and one thread at a time in the clone (change lock-shared-files): the manager, a scheduled run and the command
    /// line share it, and each of them cleans it before it writes.</summary>
    private IDisposable Hold(string url)
    {
        var key = CacheLayout.Key(RepoCache.ParseUrl(url));
        return SharedFile.Lock(Path.Join(statsFolder, "locks", key + ".lock"), "statistics of " + key, TimeSpan.FromMinutes(5));
    }

    /// <summary>The clone for <paramref name="url"/>, created on first use with only <c>origin</c>.</summary>
    private string Prepare(string url)
    {
        var uri = RepoCache.ParseUrl(url);
        var clone = Path.Join(statsFolder, "repos", CacheLayout.Key(uri));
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

    /// <summary>Fetches the branch; false when the rule repository has no such branch yet. A repository that only has the
    /// branch of YADE is read from there, and the first push starts the new branch on top of it, so no record is lost
    /// (decision 94).</summary>
    private bool Fetch(string clone)
    {
        const string current = "refs/heads/" + Branch;
        const string former = "refs/heads/" + FormerName.StatsBranch;
        var heads = git.Run(clone, "ls-remote", "origin", current, former);
        if (!heads.Succeeded)
        {
            throw new InvalidOperationException("rule repository not reachable: " + FirstLine(heads.Error));
        }

        if (heads.Output.Length == 0)
        {
            git.Run(clone, "update-ref", "-d", RemoteRef);
            return false;
        }

        var source = heads.Output.Contains(current, StringComparison.Ordinal) ? current : former;
        git.Check(clone, "fetch", "--quiet", "--no-tags", "origin", "+" + source + ":" + RemoteRef);
        return true;
    }

    /// <summary>The work tree on the remote branch, or empty on a new root branch when there is none.</summary>
    private void CheckOut(string clone, bool remote)
    {
        if (remote)
        {
            git.Check(clone, "checkout", "--quiet", "--force", "-B", Branch, RemoteRef);
        }
        else
        {
            git.Check(clone, "symbolic-ref", "HEAD", "refs/heads/" + Branch);
            git.Run(clone, "update-ref", "-d", "refs/heads/" + Branch);
            git.Check(clone, "read-tree", "--empty");
        }

        git.Check(clone, "clean", "--quiet", "-d", "-x", "--force");
    }

    /// <summary>The user's git identity, or <c>YAAR &lt;yaar@localhost&gt;</c> for this commit when git has none
    /// (pipeline agents).</summary>
    private string[] Identity(string clone) =>
        git.Run(clone, "config", "user.email").Output.Length > 0 && git.Run(clone, "config", "user.name").Output.Length > 0
            ? []
            : ["-c", "user.name=YAAR", "-c", "user.email=yaar@localhost"];

    private static string LastLine(string text)
    {
        var line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        return string.IsNullOrEmpty(line) ? "no message from git" : line;
    }

    private static string FirstLine(string text)
    {
        var line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return string.IsNullOrEmpty(line) ? "no message from git" : line;
    }
}
