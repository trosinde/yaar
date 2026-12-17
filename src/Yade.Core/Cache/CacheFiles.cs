using System.Diagnostics;
using System.Globalization;

namespace Yade.Core.Cache;

/// <summary>File helpers of the cache: lock, markers, size, delete.</summary>
internal static class CacheFiles
{
    public const string InUseMarker = ".in-use-";

    /// <summary>Exclusive lock file per repository (design D3); throws <c>cache busy: &lt;key&gt;</c> after the timeout.</summary>
    public static FileStream Lock(CacheLayout layout, string key, TimeSpan timeout)
    {
        Directory.CreateDirectory(layout.Locks);
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return new FileStream(layout.Lock(key), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException ex)
            {
                if (watch.Elapsed >= timeout)
                {
                    throw new InvalidOperationException($"cache busy: {key}", ex);
                }

                Thread.Sleep(100);
            }
        }
    }

    public static void Touch(string file, TimeProvider time)
    {
        if (!File.Exists(file))
        {
            File.WriteAllText(file, "");
        }

        File.SetLastWriteTimeUtc(file, time.GetUtcNow().UtcDateTime);
    }

    /// <summary>Name of the in-use file of a lease: <c>&lt;commit&gt;.in-use-&lt;process id&gt;-&lt;lease&gt;</c>.</summary>
    public static string InUseFile(string worktree) => worktree + InUseMarker + string.Create(CultureInfo.InvariantCulture,
        $"{Environment.ProcessId}-{Guid.NewGuid():N}");

    /// <summary>True when the process that wrote the in-use file still runs.</summary>
    public static bool IsAlive(string inUseFile)
    {
        var name = Path.GetFileName(inUseFile);
        var start = name.IndexOf(InUseMarker, StringComparison.Ordinal) + InUseMarker.Length;
        var end = name.IndexOf('-', start);
        if (end < 0 || !int.TryParse(name[start..end], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return false;
        }

        try
        {
            using var process = Process.GetProcessById(id);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    public static long Size(string folder) => Directory.Exists(folder)
        ? new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length)
        : 0;

    /// <summary>Deletes a folder, including read-only files (git object files are read-only on Windows).</summary>
    public static void DeleteDirectory(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(folder, recursive: true);
    }

    public static void DeleteFile(string file)
    {
        if (File.Exists(file))
        {
            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }
    }
}
