using System.IO;
using System.IO.Pipes;
using System.Security.Principal;

namespace Yaar.Manager.Platform;

/// <summary>One manager per Windows user (requirement "Start with Windows and single instance"): a named mutex decides;
/// a second process connects to the first one's pipe, which opens the window, and exits.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _stop = new();

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    private static string Name => "Yaar.Manager." + (WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName);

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

    /// <summary>Message of a second process: open the window.</summary>
    public const byte ShowMessage = 1;

    /// <summary>Message of a second process: run the scheduled automation (change add-manager-automation, design D4).</summary>
    public const byte RunScheduledMessage = 2;

    /// <summary>Asks the running manager to show its window; false when it did not answer.</summary>
    public static bool SignalShow() => Signal(ShowMessage);

    /// <summary>Sends <paramref name="message"/> to the running manager; false when it did not answer.</summary>
    public static bool Signal(byte message)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", Name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(3000);
            client.WriteByte(message);
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Calls <paramref name="received"/> with the message whenever a second process sends one.</summary>
    public void Listen(Action<int> received)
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
                    var message = server.ReadByte();
                    received(message < 0 ? ShowMessage : message);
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
