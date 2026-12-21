using System.Collections.Concurrent;
using Yaar.Core.Cache;

namespace Yaar.Core.Gym;

/// <summary>Files of one commit read straight from the blobless clone of the repository cache: <c>git cat-file blob
/// commit:path</c> fetches only the one file that is read, never the whole tree (change lean-fetch).</summary>
public sealed class CommitFiles(GitRunner git, string repository, string commit)
{
    private readonly ConcurrentDictionary<string, string?> _read = new(StringComparer.Ordinal);

    /// <summary>Content of <paramref name="path"/> in the commit, or null when the commit has no such file. Of a PNG it is the
    /// draw.io diagram in it as text, or a line that says there is none (change add-drawio-review).</summary>
    /// <exception cref="ArgumentException">The path leaves the repository.</exception>
    public string? Read(string path)
    {
        var normalized = CaseInput.Normalize(path);
        if (normalized.Length == 0 || normalized.Split('/').Any(part => part is ".." or "") || Path.IsPathRooted(normalized))
        {
            throw new ArgumentException($"path '{path}' is outside the repository");
        }

        return _read.GetOrAdd(normalized, file =>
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

    /// <summary>The draw.io diagram of a PNG as text; null when the commit has no such file or the picture has no diagram.</summary>
    public string? Diagram(string path) => Read(path) is { } text && text != DrawioPng.NoDiagram ? text : null;
}
