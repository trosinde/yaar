namespace Yade.Cli;

/// <summary>Reports progress at once on the calling thread, so lines appear in order (<see cref="Progress{T}"/> posts
/// them to the thread pool).</summary>
internal sealed class Reporter<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value) => report(value);
}
