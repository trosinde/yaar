using Yaar.Core.Cache;

namespace Yaar.Core;

/// <summary>State of a rule folder against its branch on the server.</summary>
public sealed record RuleFolderState(string? Branch, string? Head, int? Ahead, int? Behind, bool Dirty, string? FetchProblem);

/// <summary>The rule folder and its branch changed the same lines; nothing was changed in the folder (change
/// fix-web-rule-publish).</summary>
public sealed class RuleConflictException : InvalidOperationException
{
    public RuleConflictException()
    {
    }

    public RuleConflictException(string message)
        : base(message)
    {
    }

    public RuleConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public RuleConflictException(string branch, IReadOnlyList<string> files)
        : base($"the rule folder and the branch '{branch}' changed the same place{(files.Count == 0 ? "" : ": " + string.Join(", ", files))}") =>
        Files = files;

    /// <summary>The files both sides changed, as far as git names them.</summary>
    public IReadOnlyList<string> Files { get; } = [];
}

/// <summary>A commit that changed a rule file.</summary>
public sealed record RuleCommit(string Commit, string Date, string Author, string Subject);

/// <summary>Git work on a rule repository folder: branches, clone, branch check, sync (change add-guided-project-setup).</summary>
public sealed class RuleRepository(GitRunner git)
{
    /// <summary>Branches of a remote repository and its default branch, through <c>git ls-remote</c>.</summary>
    public (string? DefaultBranch, IReadOnlyList<string> Branches) RemoteBranches(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        if (url.StartsWith('-'))
        {
            throw new ArgumentException("not a repository URL", nameof(url));
        }

        var heads = git.Run(null, "ls-remote", "--heads", url);
        if (!heads.Succeeded)
        {
            throw new InvalidOperationException("no access to the rule repository: " + FirstLine(heads.Error));
        }

        var branches = heads.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('\t'))
            .Where(parts => parts.Length == 2 && parts[1].StartsWith("refs/heads/", StringComparison.Ordinal))
            .Select(parts => parts[1]["refs/heads/".Length..])
            .ToList();
        string? defaultBranch = null;
        var head = git.Run(null, "ls-remote", "--symref", url, "HEAD");
        if (head.Succeeded && head.Output.Split('\n').FirstOrDefault(l => l.StartsWith("ref: refs/heads/", StringComparison.Ordinal)) is { } symref)
        {
            defaultBranch = symref["ref: refs/heads/".Length..].Split('\t')[0].Trim();
        }

        return (defaultBranch, branches.Order(StringComparer.Ordinal).ToList());
    }

    /// <summary>Clones <paramref name="url"/> on <paramref name="branch"/> into an empty or missing folder, or reuses a
    /// clone of the same URL there (fetch, check out the branch). Returns what was done.</summary>
    public string CloneOrReuse(string url, string branch, string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        if (!Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            git.Check(null, "clone", "--quiet", "--branch", branch, "--", url, folder);
            return "cloned";
        }

        if (!IsWorkTree(folder))
        {
            throw new InvalidOperationException($"{folder} is not empty and not a git repository");
        }

        var origin = git.Run(folder, "config", "--get", "remote.origin.url").Output;
        if (!SameUrl(origin, url))
        {
            throw new InvalidOperationException($"{folder} is a clone of {origin}, not of {url}");
        }

        git.Check(folder, "fetch", "--quiet", "origin");
        if (CurrentBranch(folder) != branch)
        {
            git.Check(folder, "checkout", "--quiet", branch);
        }

        return "reused";
    }

    public bool IsWorkTree(string folder) =>
        Directory.Exists(folder) && git.Run(folder, "rev-parse", "--is-inside-work-tree").Output == "true";

    /// <summary>The checked-out branch, or null when the folder is no git work tree or HEAD is detached.</summary>
    public string? CurrentBranch(string folder)
    {
        if (!IsWorkTree(folder))
        {
            return null;
        }

        var branch = git.Run(folder, "rev-parse", "--abbrev-ref", "HEAD").Output;
        return branch.Length == 0 || branch == "HEAD" ? null : branch;
    }

    public IReadOnlyList<string> LocalBranches(string folder) => IsWorkTree(folder)
        ? git.Check(folder, "branch", "--format=%(refname:short)").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        : [];

    /// <summary>Short commit of HEAD, or null.</summary>
    public string? Head(string folder) =>
        git.Run(folder, "rev-parse", "--short", "HEAD") is { Succeeded: true } head ? head.Output : null;

    /// <summary>Throws when the folder is a git work tree on another branch than <paramref name="expected"/>.</summary>
    public void EnsureBranch(string folder, string? expected)
    {
        if (expected is null || !IsWorkTree(folder))
        {
            return;
        }

        var current = CurrentBranch(folder) ?? "(detached)";
        if (current != expected)
        {
            throw new InvalidOperationException($"rule folder is on '{current}', project expects '{expected}': git checkout {expected}");
        }
    }

    /// <summary>Fetches and fast-forwards the rule branch; never merges or pushes.</summary>
    public string Sync(string folder, string branch)
    {
        EnsureBranch(folder, branch);
        git.Check(folder, "fetch", "--quiet", "origin");
        DropArrivingCopies(folder, "origin/" + branch);
        var before = Head(folder);
        var merge = git.Run(folder, "merge", "--ff-only", "--quiet", "origin/" + branch);
        if (!merge.Succeeded)
        {
            throw new InvalidOperationException($"rule branch '{branch}' cannot be fast-forwarded (local commits or changes): " + FirstLine(merge.Error));
        }

        var after = Head(folder);
        return before == after ? $"up to date ({after})" : $"updated {before} -> {after}";
    }

    /// <summary>Brings the folder up to date and keeps its own work on top (change fix-web-rule-publish): changes of tracked files
    /// are committed, then the commits that are not on the branch are put on its newest state. What the branch has by now
    /// disappears from them. For the rule folder of YAAR Web, which nobody opens in an editor; <see cref="Sync"/> stays the way for
    /// the folder of a person. When both sides changed the same place nothing is changed and
    /// <see cref="RuleConflictException"/> names the files.</summary>
    public string SyncKeepingLocal(string folder, string branch)
    {
        AbortRebase(folder);
        EnsureBranch(folder, branch);
        git.Check(folder, "fetch", "--quiet", "origin");
        var incoming = "origin/" + branch;
        DropArrivingCopies(folder, incoming);
        if (git.Run(folder, "status", "--porcelain", "--untracked-files=no").Output.Length > 0)
        {
            git.Check(folder, "add", "--update");
            git.Check(folder, "commit", "--quiet", "-m", "Changes of the rule folder");
        }

        var before = Head(folder);
        // Published work that reached the branch is left out, so a later change of the same line is no conflict with it.
        // Otherwise: without local commits this is a fast-forward, and a commit whose content is on the branch becomes empty and
        // goes; the mark of what was published moves along.
        var arrived = PublishedArrived(folder, incoming);
        var rebase = arrived
            ? git.Run(folder, "rebase", "--quiet", "--empty=drop", "--onto", incoming, PublishedMark)
            : git.Run(folder, "rebase", "--quiet", "--empty=drop", "--update-refs", incoming);
        if (!rebase.Succeeded)
        {
            var files = git.Run(folder, "diff", "--name-only", "--diff-filter=U").Output
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            AbortRebase(folder);
            throw files.Length > 0 ? new RuleConflictException(branch, files)
                : new RuleConflictException($"the rule folder could not be put on '{branch}': " + FirstLine(rebase.Error.Length > 0 ? rebase.Error : rebase.Output));
        }

        if (arrived)
        {
            git.Run(folder, "branch", "--quiet", "-D", PublishedMark);
        }

        var after = Head(folder);
        return before == after ? $"up to date ({after})" : $"updated {before} -> {after}";
    }

    private const string PublishedMark = "yaar-published";

    /// <summary>Remembers the state of the folder that was published through a pull request, until it is on the branch.</summary>
    public void MarkPublished(string folder) => git.Check(folder, "branch", "--force", PublishedMark);

    /// <summary>True when everything published last is on the branch with the same content.</summary>
    private bool PublishedArrived(string folder, string incoming)
    {
        if (!git.Run(folder, "merge-base", "--is-ancestor", "refs/heads/" + PublishedMark, "HEAD").Succeeded)
        {
            return false;
        }

        var files = git.Run(folder, "-c", "core.quotepath=false", "diff", "--name-only", "--no-renames", incoming + "..." + PublishedMark);
        return files.Succeeded && (files.Output.Length == 0
            || git.Run(folder, ["diff", "--quiet", incoming, PublishedMark, "--", .. files.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)]).Succeeded);
    }

    /// <summary>Ends a rebase that a stopped process left behind; the folder is as before it.</summary>
    private void AbortRebase(string folder)
    {
        if (Directory.Exists(Path.Join(folder, ".git", "rebase-merge")) || Directory.Exists(Path.Join(folder, ".git", "rebase-apply")))
        {
            git.Check(folder, "rebase", "--abort");
        }
    }

    /// <summary>The files in which HEAD differs from the state of the branch it stands on: new or changed ones, and deleted
    /// ones (change fix-web-rule-publish).</summary>
    public (IReadOnlyList<string> Changed, IReadOnlyList<string> Deleted) OwnFiles(string folder, string branch)
    {
        IReadOnlyList<string> Files(string filter) =>
            git.Check(folder, "-c", "core.quotepath=false", "diff", "--name-only", "--no-renames", "--diff-filter=" + filter, "origin/" + branch + "...HEAD")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return (Files("d"), Files("D"));
    }

    /// <summary>Gives the folder the state of the branch. Its own work is kept in a local branch, whose name is returned
    /// (change fix-web-rule-publish).</summary>
    public string TakeBranch(string folder, string branch, DateTimeOffset now)
    {
        AbortRebase(folder);
        git.Check(folder, "fetch", "--quiet", "origin");
        git.Check(folder, "add", "--all");
        if (!git.Run(folder, "diff", "--cached", "--quiet").Succeeded)
        {
            git.Check(folder, "commit", "--quiet", "-m", "Changes of the rule folder");
        }

        var kept = "yaar-kept/" + now.UtcDateTime.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        git.Check(folder, "branch", "--force", kept);
        git.Check(folder, "reset", "--hard", "--quiet", "origin/" + branch);
        git.Run(folder, "branch", "--quiet", "-D", PublishedMark);
        return kept;
    }

    /// <summary>A gym result or a released rule that YAAR published through a pull request is still in the folder as an
    /// untracked or changed file; once the rule branch brings the same content, the local copy is dropped so the
    /// fast-forward is not stopped by it (change add-direct-push, design D5). Every other change stays and still stops
    /// the sync.</summary>
    private void DropArrivingCopies(string folder, string incoming)
    {
        var status = git.RunUntrimmed(folder, "status", "--porcelain", "--untracked-files=all");
        if (!status.Succeeded)
        {
            return;
        }

        foreach (var line in status.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')))
        {
            if (line.Length < 4 || line[3] == '"' || !(line.StartsWith("?? ", StringComparison.Ordinal) || line.StartsWith(" M ", StringComparison.Ordinal)))
            {
                continue;
            }

            var path = line[3..].Trim();
            var arriving = git.Run(folder, "rev-parse", "--verify", "--quiet", incoming + ":" + path);
            var local = git.Run(folder, "hash-object", "--", path);
            if (!arriving.Succeeded || !local.Succeeded || arriving.Output != local.Output)
            {
                continue;
            }

            if (line[0] == '?')
            {
                File.Delete(Path.Join(folder, path));
            }
            else
            {
                git.Check(folder, "checkout", "--quiet", "--", path);
            }
        }
    }

    /// <summary>Branch, head, commits not pushed (<c>Ahead</c>) and not pulled (<c>Behind</c>) against
    /// <c>origin/&lt;branch&gt;</c>, and uncommitted changes; with <paramref name="fetch"/> after a fetch (change
    /// add-manager-train, design D6). Null when the folder is no git work tree.</summary>
    public RuleFolderState? State(string folder, string? branch, bool fetch)
    {
        if (!IsWorkTree(folder))
        {
            return null;
        }

        var current = CurrentBranch(folder);
        var target = branch ?? current;
        string? fetchProblem = null;
        if (fetch && git.Run(folder, "fetch", "--quiet", "origin") is { Succeeded: false } failed)
        {
            fetchProblem = FirstLine(failed.Error);
        }

        int? Count(string range) =>
            git.Run(folder, "rev-list", "--count", range) is { Succeeded: true } counted
            && int.TryParse(counted.Output, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n)
                ? n
                : null;

        var tracked = target is not null && git.Run(folder, "rev-parse", "--verify", "--quiet", "origin/" + target).Succeeded;
        // Reads only: no index refresh, so a commit running at the same time never meets a held index.lock.
        var dirty = git.Run(folder, "--no-optional-locks", "status", "--porcelain") is { Succeeded: true } status && status.Output.Length > 0;
        return new RuleFolderState(current, Head(folder),
            tracked ? Count("origin/" + target + "..HEAD") : null,
            tracked ? Count("HEAD..origin/" + target) : null,
            dirty, fetchProblem);
    }

    /// <summary>Pushes the rule branch to <c>origin</c> as a fast-forward only; never forces. Returns git's summary.</summary>
    public string Push(string folder, string branch)
    {
        EnsureBranch(folder, branch);
        var push = git.Run(folder, "push", "--porcelain", "origin", "HEAD:refs/heads/" + branch);
        if (!push.Succeeded)
        {
            throw new InvalidOperationException($"push of '{branch}' refused (pull first with Sync rules): " + PushProblem(push.Error, push.Output));
        }

        return $"pushed {Head(folder)} to origin/{branch}";
    }

    /// <summary>The last <paramref name="max"/> commits that changed <paramref name="relativePath"/>, newest first.</summary>
    public IReadOnlyList<RuleCommit> History(string folder, string relativePath, int max)
    {
        if (!IsWorkTree(folder))
        {
            return [];
        }

        var log = git.Run(folder, "log", "-n", max.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--date=short", "--format=%h%x09%ad%x09%an%x09%s", "--", relativePath);
        return !log.Succeeded ? [] : [.. log.Output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', 4))
            .Where(parts => parts.Length == 4)
            .Select(parts => new RuleCommit(parts[0], parts[1], parts[2], parts[3].Trim()))];
    }

    /// <summary>The same repository address, whatever its case and a slash at the end.</summary>
    public static bool SameUrl(string a, string b) =>
        string.Equals(a.Trim().TrimEnd('/'), b.Trim().TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The line that says why git refused: git prints warnings first (for example the SSH "SECURITY WARNING" about the key
    /// exchange), which hid the real reason.
    /// </summary>
    internal static string PushProblem(string error, string output)
    {
        var lines = (error + "\n" + output).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var reason = lines.FirstOrDefault(line =>
            line.StartsWith("error:", StringComparison.Ordinal)
            || line.StartsWith("fatal:", StringComparison.Ordinal)
            || line.StartsWith("remote:", StringComparison.Ordinal)
            || line.Contains("[rejected]", StringComparison.Ordinal)
            || line.Contains("[remote rejected]", StringComparison.Ordinal));
        return reason ?? FirstLine(error.Length > 0 ? error : output);
    }

    /// <summary>The first line that is not a git warning, or the first line when there is only warnings.</summary>
    private static string FirstLine(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries);
        return lines.FirstOrDefault(line => line.Length > 0 && !line.StartsWith("warning:", StringComparison.Ordinal))
            ?? lines[0];
    }
}
