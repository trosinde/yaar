using System.Security.Cryptography;
using System.Text;

namespace Yaar.Core.Cache;

/// <summary>Folders of the repository cache (design D2).</summary>
public sealed class CacheLayout
{
    public const string EnvironmentVariable = "YAAR_CACHE";

    public CacheLayout(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
    }

    public string Root { get; }

    public string Repos => Path.Join(Root, "repos");

    public string Worktrees => Path.Join(Root, "worktrees");

    public string Locks => Path.Join(Root, "locks");

    public string Repo(string key) => Path.Join(Repos, key + ".git");

    public string RepoLastUsed(string key) => Path.Join(Repos, key + ".last-used");

    public string WorktreeFolder(string key) => Path.Join(Worktrees, key);

    public string Worktree(string key, string commit) => Path.Join(Worktrees, key, commit);

    public string Lock(string key) => Path.Join(Locks, key + ".lock");

    /// <summary>Option <c>--cache</c>, else <c>YAAR_CACHE</c>, else <c>&lt;LocalApplicationData&gt;/yaar/cache</c>.</summary>
    public static string ResolveRoot(string? option, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!string.IsNullOrWhiteSpace(option))
        {
            return option;
        }

        var variable = environment(EnvironmentVariable);
        return !string.IsNullOrWhiteSpace(variable)
            ? variable
            : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yaar", "cache");
    }

    /// <summary>Host and path of the URL as a folder name plus 8 hex characters of its SHA-256,
    /// e.g. <c>dev.example.local_org_project_repo-3f2a9c1d</c>.</summary>
    public static string Key(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var host = string.IsNullOrEmpty(url.Host) ? "local" : url.Host;
        var path = url.AbsolutePath.Trim('/');
        if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^4];
        }

        var normalized = (host + "/" + path).ToLowerInvariant();
        var name = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            name.Append(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' ? c : '_');
        }

        var readable = name.ToString().Trim('_');
        if (readable.Length > 60)
        {
            readable = readable[..60];
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))[..8];
        return readable + "-" + hash;
    }
}
