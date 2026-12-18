using System.Globalization;
using Yade.Core.Cache;

namespace Yade.Core.Stats;

/// <summary>Result of <see cref="StatsBranch.Collect"/>: records now on the branch (new or already there) and the
/// number of new ones.</summary>
public sealed record CollectResult(IReadOnlyList<UsageRecord> Stored, int Added);

/// <summary>The branch <c>yade-stats</c> of a rule repository, written and read through a clone of its own below the
/// statistics folder, so the rule branch and the user's working copy stay untouched (change add-rule-usage-stats,
/// design D3).</summary>
public sealed class StatsBranch(GitRunner git, string statsFolder)
{
    public const string Branch = "yade-stats";
    private const string RemoteRef = "refs/remotes/origin/" + Branch;
    private const int Attempts = 3;

    /// <summary>Stores the records on the branch, one file each, and pushes. A record already on the branch is not
    /// stored again. A failed push is tried again on top of the branch's new state, at most three times.</summary>
    public CollectResult Collect(string url, IReadOnlyList<UsageRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var clone = Prepare(url);
        for (var attempt = 1; ; attempt++)
        {
            var remote = Fetch(clone);
            CheckOut(clone, remote);
            var added = 0;
            foreach (var record in records)
            {
                var file = Path.Join(clone, record.BranchPath);
                if (File.Exists(file))
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, record.ToJson());
                added++;
            }

            if (added == 0)
            {
                return new CollectResult(records, 0);
            }

            git.Check(clone, "add", "--all", "--", "records");
            git.Check(clone, [.. Identity(clone), "-c", "commit.gpgsign=false", "commit", "--quiet", "-m",
                string.Create(CultureInfo.InvariantCulture, $"yade stats: {added} records")]);
            var push = git.Run(clone, "push", "--quiet", "origin", "HEAD:refs/heads/" + Branch);
            if (push.Succeeded)
            {
                return new CollectResult(records, added);
            }

            // Usually someone else pushed in between: start again from their state (records are new files, so this
            // cannot conflict). A lasting problem, such as missing rights, ends after the last attempt.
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
        var clone = Prepare(url);
        if (!Fetch(clone))
        {
            return [];
        }

        CheckOut(clone, remote: true);
        var folder = Path.Join(clone, "records");
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var records = new List<UsageRecord>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            try
            {
                records.Add(UsageRecord.Parse(File.ReadAllText(file), Path.GetRelativePath(clone, file).Replace('\\', '/')));
            }
            catch (InvalidOperationException ex)
            {
                problems?.Add(ex.Message);
            }
        }

        return records;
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

    /// <summary>Fetches the branch; false when the rule repository has no such branch yet.</summary>
    private bool Fetch(string clone)
    {
        var heads = git.Run(clone, "ls-remote", "origin", "refs/heads/" + Branch);
        if (!heads.Succeeded)
        {
            throw new InvalidOperationException("rule repository not reachable: " + FirstLine(heads.Error));
        }

        if (heads.Output.Length == 0)
        {
            git.Run(clone, "update-ref", "-d", RemoteRef);
            return false;
        }

        git.Check(clone, "fetch", "--quiet", "--no-tags", "origin", "+refs/heads/" + Branch + ":" + RemoteRef);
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

    /// <summary>The user's git identity, or <c>YADE &lt;yade@localhost&gt;</c> for this commit when git has none
    /// (pipeline agents).</summary>
    private string[] Identity(string clone) =>
        git.Run(clone, "config", "user.email").Output.Length > 0 && git.Run(clone, "config", "user.name").Output.Length > 0
            ? []
            : ["-c", "user.name=YADE", "-c", "user.email=yade@localhost"];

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
