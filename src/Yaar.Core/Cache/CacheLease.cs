namespace Yaar.Core.Cache;

/// <summary>A worktree in use (design D4). Dispose when done: the worktree may then be cleaned up.</summary>
public sealed class CacheLease : IDisposable
{
    private readonly string _inUseFile;
    private readonly TimeProvider _time;
    private bool _disposed;

    internal CacheLease(string key, string commit, string workingCopy, TimeProvider time)
    {
        Key = key;
        Commit = commit;
        WorkingCopy = workingCopy;
        _time = time;
        _inUseFile = CacheFiles.InUseFile(workingCopy);
        File.WriteAllText(_inUseFile, "");
    }

    /// <summary>Repository key, see <see cref="CacheLayout.Key"/>.</summary>
    public string Key { get; }

    public string Commit { get; }

    /// <summary>Folder with the files of <see cref="Commit"/>. Read only: YAAR never writes into it.</summary>
    public string WorkingCopy { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CacheFiles.DeleteFile(_inUseFile);
        CacheFiles.Touch(WorkingCopy + ".last-used", _time);
    }
}
