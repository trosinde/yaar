using System.Collections.Concurrent;
using Yaar.Core.Cache;

namespace Yaar.Core.Gym;

/// <summary>Files of one commit read straight from the blobless clone of the repository cache: <c>git cat-file blob
/// commit:path</c> fetches only the one file that is read, never the whole tree (change lean-fetch).</summary>
public sealed class CommitFiles(GitRunner git, string repository, string commit)
{
    private readonly ConcurrentDictionary<string, string?> _read = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, IReadOnlyList<string>?> _listed = new(StringComparer.Ordinal);

    /// <summary>Content of <paramref name="path"/> in the commit, or null when the commit has no such file. Of a PNG it is the
    /// draw.io diagram in it as text, or a line that says there is none (change add-drawio-review).</summary>
    /// <exception cref="ArgumentException">The path leaves the repository.</exception>
    public string? Read(string path)
    {
        return _read.GetOrAdd(Inside(path, CaseInput.Normalize(path)), file =>
        {
            if (DrawioPng.IsPicture(file))
            {
                return git.ReadBlob(repository, commit, file, DrawioPng.MaxBytes) is { } picture
                    ? DrawioPng.Describe(picture) ?? DrawioPng.NoDiagram
                    : null;
            }

            var result = git.RunUntrimmed(repository, "cat-file", "blob", commit + ":" + file);
            return result.Succeeded ? result.Output : null;
        });
    }

    /// <summary>Names of the files and folders directly in <paramref name="folder"/> of the commit, folders with a trailing <c>/</c>; empty or
    /// <c>.</c> is the root. Null when the commit has no such folder. Submodules are left out. The clone has all trees, so nothing is
    /// fetched (change add-list-folder).</summary>
    /// <exception cref="ArgumentException">The path leaves the repository.</exception>
    public IReadOnlyList<string>? List(string folder)
    {
        var normalized = ListFolderTool.NormalizeFolder(folder);
        return _listed.GetOrAdd(normalized.Length == 0 ? "" : Inside(folder, normalized) + "/", prefix =>
        {
            // The trailing slash matters: with <commit>:<path> git would fetch the content when the path is a file. Literal: a path such as
            // :(top)docs is a name, not a pattern.
            string[] all = ["--literal-pathspecs", "ls-tree", "-z", "--full-tree", commit];
            var result = git.RunUntrimmed(repository, prefix.Length == 0 ? all : [.. all, "--", prefix]);
            if (!result.Succeeded)
            {
                return null;
            }

            // <mode> <type> <object>\t<path>
            var entries = result.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(e => e.Split('\t', 2)).Where(e => e.Length == 2).ToList();
            return entries.Count == 0
                ? null
                : [.. entries.Where(e => !e[0].Contains(" commit ", StringComparison.Ordinal))
                    .Select(e => e[1][prefix.Length..] + (e[0].Contains(" tree ", StringComparison.Ordinal) ? "/" : ""))];
        });
    }

    private static string Inside(string path, string normalized) =>
        normalized.Length == 0 || normalized.Split('/').Any(part => part is ".." or "") || Path.IsPathRooted(normalized)
            ? throw new ArgumentException($"path '{path}' is outside the repository")
            : normalized;

    /// <summary>The draw.io diagram of a PNG as text; null when the commit has no such file or the picture has no diagram.</summary>
    public string? Diagram(string path) => Read(path) is { } text && text != DrawioPng.NoDiagram ? text : null;
}
