using System.IO;
using System.IO.Pipes;
using System.Security.Principal;

namespace Yade.Manager.Platform;

/// <summary>One manager per Windows user (requirement "Start with Windows and single instance"): a named mutex decides;
/// a second process connects to the first one's pipe, which opens the window, and exits.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _stop = new();

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    private static string Name => "Yade.Manager." + (WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName);

    /// <summary>The instance when this process is the first, otherwise null.</summary>
    public static SingleInstance? TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, @"Local\" + Name, out var created);
        if (created)
        {
            return new SingleInstance(mutex);
        }

        mutex.Dispose();
        return null;
    }

    /// <summary>Asks the running manager to show its window; false when it did not answer.</summary>
    public static bool SignalShow()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", Name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(3000);
            client.WriteByte(1);
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Calls <paramref name="show"/> whenever a second process asks.</summary>
    public void Listen(Action show)
    {
        _ = Task.Run(async () =>
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                    show();
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (IOException)
                {
                    await Task.Delay(500).ConfigureAwait(false);
                }
            }
        });
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Not the owning thread: closing the handle frees the mutex as well.
        }

        _mutex.Dispose();
    }
}
