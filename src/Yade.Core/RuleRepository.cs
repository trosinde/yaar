using Yade.Core.Cache;

namespace Yade.Core;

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
        var before = Head(folder);
        var merge = git.Run(folder, "merge", "--ff-only", "--quiet", "origin/" + branch);
        if (!merge.Succeeded)
        {
            throw new InvalidOperationException($"rule branch '{branch}' cannot be fast-forwarded (local commits or changes): " + FirstLine(merge.Error));
        }

        var after = Head(folder);
        return before == after ? $"up to date ({after})" : $"updated {before} -> {after}";
    }

    private static bool SameUrl(string a, string b) =>
        string.Equals(a.Trim().TrimEnd('/'), b.Trim().TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    private static string FirstLine(string text) => text.Split('\n')[0].Trim();
}
