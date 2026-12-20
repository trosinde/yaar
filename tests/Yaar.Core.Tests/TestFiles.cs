using System.Globalization;
using Yaar.Core.Cache;

namespace Yaar.Core.Tests;

/// <summary>The repository root, found above the test output by <c>Yaar.slnx</c>.</summary>
internal static class Repo
{
    public static string Root { get; } = FindRoot();

    public static string Demo(params string[] parts) => Path.Join([Root, "demo", .. parts]);

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yaar.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yaar.slnx not found above the test output.");
    }
}

/// <summary>A rule root in the temp folder with synthetic files; deleted on dispose.</summary>
internal sealed class TempRoot : IDisposable
{
    public string Root { get; } = Path.Join(Path.GetTempPath(), "yaar-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public TempRoot() => Directory.CreateDirectory(Root);

    public TempRoot With(string relative, string content)
    {
        var file = Path.Join(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content.Replace("\r\n", "\n", StringComparison.Ordinal));
        return this;
    }

    public void Dispose() => CacheFiles.DeleteDirectory(Root);
}

/// <summary>A synthetic git repository in the temp folder, reachable as a <c>file://</c> URL.</summary>
internal sealed class SourceRepo : IDisposable
{
    private readonly TempRoot _temp = new();
    private readonly GitRunner _git = new();
    private int _commits;

    public SourceRepo()
    {
        Folder = Path.Join(_temp.Root, "source");
        Directory.CreateDirectory(Folder);
        _git.Check(Folder, "init", "--quiet", "-b", "main");
        _git.Check(Folder, "config", "user.name", "YAAR Test");
        _git.Check(Folder, "config", "user.email", "test@example.local");
        _git.Check(Folder, "config", "commit.gpgsign", "false");
    }

    public string Folder { get; }

    public string Url => new Uri(Folder).AbsoluteUri;

    /// <summary>Commits <c>file.txt</c> with content <c>change &lt;n&gt;</c>; returns the commit id.</summary>
    public string Commit()
    {
        _commits++;
        var text = "change " + _commits.ToString(CultureInfo.InvariantCulture);
        File.WriteAllText(Path.Join(Folder, "file.txt"), text);
        _git.Check(Folder, "add", "--all");
        _git.Check(Folder, "commit", "--quiet", "-m", text);
        return _git.Check(Folder, "rev-parse", "HEAD");
    }

    public void Dispose() => _temp.Dispose();
}
