using System.Globalization;
using System.Text.RegularExpressions;

namespace Yade.Core.Cache;

/// <summary>One clone per repository and machine, fetch only when a commit is missing, one worktree per commit
/// (spec <c>repo-cache</c>).</summary>
public sealed partial class RepoCache(CacheLayout layout, GitRunner git, TimeProvider? time = null)
{
    public const string CredentialsMessage = "repository URL must not contain credentials; use the git credential helper";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Told before the slow steps (first clone, fetch of a ref), so a command can show what it waits for.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>How long a checkout waits for another process that changes the same clone.</summary>
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromMinutes(5);

    [GeneratedRegex("^[0-9a-f]{40}([0-9a-f]{24})?$", RegexOptions.CultureInvariant)]
    private static partial Regex CommitPattern();

    /// <summary>Returns a lease on a worktree with <paramref name="commit"/>. Clones on first use; fetches
    /// <paramref name="gitRef"/> only when the commit is not in the clone yet.</summary>
    /// <exception cref="ArgumentException">Invalid URL (credentials, scheme), ref or commit.</exception>
    /// <exception cref="InvalidOperationException">git failed, the commit is missing, or the cache is busy.</exception>
    public CacheLease Checkout(string url, string gitRef, string commit)
    {
        var uri = ParseUrl(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(gitRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(commit);
        if (gitRef.StartsWith('-') || gitRef.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException($"invalid ref '{gitRef}'", nameof(gitRef));
        }

        commit = commit.Trim().ToLowerInvariant();
        if (!CommitPattern().IsMatch(commit))
        {
            throw new ArgumentException($"commit must be a full commit id (40 hex characters): '{commit}'", nameof(commit));
        }

        var key = CacheLayout.Key(uri);
        var bare = layout.Repo(key);
        var worktree = layout.Worktree(key, commit);
        using (CacheFiles.Lock(layout, key, LockTimeout))
        {
            if (!Directory.Exists(bare))
            {
                Clone(url, bare);
            }

            Fetch(bare, gitRef, commit);
            if (!File.Exists(Path.Join(worktree, ".git")))
            {
                if (Directory.Exists(worktree))
                {
                    CacheFiles.DeleteDirectory(worktree);
                    git.Run(bare, "worktree", "prune");
                }

                Directory.CreateDirectory(layout.WorktreeFolder(key));
                git.Check(bare, "worktree", "add", "--detach", "--quiet", worktree, commit);
            }

            CacheFiles.Touch(layout.RepoLastUsed(key), _time);
            CacheFiles.Touch(worktree + ".last-used", _time);
            return new CacheLease(key, commit, worktree, _time);
        }
    }

    /// <summary>Makes sure <paramref name="commit"/> is in the clone (clone or fetch <paramref name="gitRef"/> when
    /// missing) without a worktree, e.g. the target branch of a pull request.</summary>
    public void EnsureCommit(string url, string gitRef, string commit)
    {
        var uri = ParseUrl(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(gitRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(commit);
        if (gitRef.StartsWith('-') || gitRef.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException($"invalid ref '{gitRef}'", nameof(gitRef));
        }

        commit = commit.Trim().ToLowerInvariant();
        if (!CommitPattern().IsMatch(commit))
        {
            throw new ArgumentException($"commit must be a full commit id (40 hex characters): '{commit}'", nameof(commit));
        }

        var key = CacheLayout.Key(uri);
        var bare = layout.Repo(key);
        using (CacheFiles.Lock(layout, key, LockTimeout))
        {
            if (!Directory.Exists(bare))
            {
                Clone(url, bare);
            }

            Fetch(bare, gitRef, commit);
            CacheFiles.Touch(layout.RepoLastUsed(key), _time);
        }
    }

    /// <summary>Folder of the bare clone of <paramref name="url"/>.</summary>
    public string ClonePath(string url) => layout.Repo(CacheLayout.Key(ParseUrl(url)));

    private void Fetch(string bare, string gitRef, string commit)
    {
        if (HasCommit(bare, commit))
        {
            return;
        }

        Log?.Invoke($"fetching {gitRef} (commits only, no file contents) ...");
        git.Check(bare, "fetch", "--quiet", "origin", gitRef);
        if (!HasCommit(bare, commit))
        {
            throw new InvalidOperationException($"commit {commit} not found in {gitRef}");
        }
    }

    /// <summary>Accepts https, ssh and file URLs without credentials (design D6). An ssh user name without
    /// password, e.g. <c>ssh://git@host/repo</c>, is allowed.</summary>
    public static Uri ParseUrl(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            throw new ArgumentException("not a repository URL; expected https://, ssh:// or file://", nameof(url));
        }

        if (uri.UserInfo.Length > 0 && !(uri.Scheme == Uri.UriSchemeSsh && !uri.UserInfo.Contains(':', StringComparison.Ordinal)))
        {
            throw new ArgumentException(CredentialsMessage, nameof(url));
        }

        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeSsh && uri.Scheme != Uri.UriSchemeFile)
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture,
                $"unsupported repository URL scheme '{uri.Scheme}' (expected https, ssh, file)"), nameof(url));
        }

        return uri;
    }

    private void Clone(string url, string bare)
    {
        Directory.CreateDirectory(layout.Repos);
        var temp = bare + ".tmp-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        try
        {
            Log?.Invoke($"first use of {CacheLayout.Key(ParseUrl(url))}: cloning commits only, no file contents ...");
            git.Check(null, "clone", "--bare", "--filter=blob:none", "--quiet", "--", url, temp);
            Directory.Move(temp, bare);
        }
        finally
        {
            CacheFiles.DeleteDirectory(temp);
        }
    }

    /// <summary>Checks the clone only: without <c>--no-lazy-fetch</c> a blobless clone would fetch a missing commit
    /// object by id, which some servers refuse and which skips the ref.</summary>
    private bool HasCommit(string bare, string commit) =>
        git.Run(bare, "--no-lazy-fetch", "cat-file", "-e", commit + "^{commit}").Succeeded;
}
