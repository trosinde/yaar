using System.Diagnostics;
using System.Globalization;

namespace Yaar.Core;

/// <summary>Files that the manager, the command line and scheduled runs use at the same time (change lock-shared-files): a reader
/// never sees half a file, and two processes never overwrite each other's change.</summary>
public static class SharedFile
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>Writes the text next to the file and puts it in place in one step.</summary>
    public static void WriteText(string file, string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        var temporary = string.Create(CultureInfo.InvariantCulture, $"{file}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, text);
            // Windows refuses to replace a file while somebody reads it; that takes milliseconds.
            Retry(() =>
            {
                File.Move(temporary, file, overwrite: true);
                return true;
            });
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>Reads the whole file, also when another process replaces it at this moment.</summary>
    public static string ReadText(string file) => Retry(() => File.ReadAllText(file));

    /// <summary>Holds <paramref name="lockFile"/> until the result is disposed; only one holder at a time on this computer. The file
    /// stays, because deleting it would let two processes hold it.</summary>
    /// <param name="lockFile">The lock file; its folder is created.</param>
    /// <param name="what">Named in the message, e.g. <c>decisions of pull request 42</c>.</param>
    /// <param name="timeout">How long to wait for the holder.</param>
    /// <exception cref="InvalidOperationException">Somebody else held it longer than <paramref name="timeout"/>.</exception>
    public static IDisposable Lock(string lockFile, string what, TimeSpan timeout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lockFile);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(lockFile))!);
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return new FileStream(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException ex)
            {
                if (watch.Elapsed >= timeout)
                {
                    throw new InvalidOperationException($"{what}: in use by another YAAR process; try again", ex);
                }

                Thread.Sleep(50);
            }
        }
    }

    private static T Retry<T>(Func<T> step)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return step();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                && ex is not (FileNotFoundException or DirectoryNotFoundException) && watch.Elapsed < Patience)
            {
                Thread.Sleep(20);
            }
        }
    }
}
