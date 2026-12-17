using System.Globalization;

namespace Yade.Core.Tests;

/// <summary>The repository root, found above the test output by <c>Yade.slnx</c>.</summary>
internal static class Repo
{
    public static string Root { get; } = FindRoot();

    public static string Demo(params string[] parts) => Path.Join([Root, "demo", .. parts]);

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Yade.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Yade.slnx not found above the test output.");
    }
}

/// <summary>A rule root in the temp folder with synthetic files; deleted on dispose.</summary>
internal sealed class TempRoot : IDisposable
{
    public string Root { get; } = Path.Join(Path.GetTempPath(), "yade-tests", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));

    public TempRoot() => Directory.CreateDirectory(Root);

    public TempRoot With(string relative, string content)
    {
        var file = Path.Join(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content.Replace("\r\n", "\n", StringComparison.Ordinal));
        return this;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
