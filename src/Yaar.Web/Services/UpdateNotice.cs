using Yaar.Application;

namespace Yaar.Web.Services;

/// <summary>The check once a day in the container (change add-web-update-notice, D1, D4): first one minute after the start, then
/// every 24 hours, through <see cref="ReleaseCheckService"/>. A failed check is tried again the next day. Off with
/// <c>YAAR_UPDATE_CHECK=false</c>. YAAR Web never updates itself.</summary>
public sealed class UpdateNotice : BackgroundService
{
    private readonly ReleaseCheckService _check;
    private readonly TimeProvider _time;

    public UpdateNotice(IConfiguration configuration, WebPaths paths, TimeProvider time, HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(paths);
        _time = time;
        Enabled = !string.Equals(configuration[UpdateCheck.SwitchVariable], "false", StringComparison.OrdinalIgnoreCase);
        var repository = configuration[UpdateCheck.RepositoryVariable] is { Length: > 0 } configured ? configured : UpdateCheck.Repository;
        _check = new ReleaseCheckService(repository, Path.Join(paths.Root, "update.json"), time, handler);
    }

    /// <summary>The version this server runs, as the status bar shows it.</summary>
    public static string Running { get; } = Components.Layout.Shell.DisplayVersion(typeof(UpdateNotice).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
        .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion);

    public bool Enabled { get; }

    public UpdateState State => _check.State;

    /// <summary>The release to offer, or null; after an update to it, null.</summary>
    public ReleaseInfo? Available => Enabled && UpdateCheck.IsNewer(State.Newest, Running) ? State.Newest : null;

    /// <summary>One check now; with the check off, nothing.</summary>
    public Task<UpdateState> CheckAsync(CancellationToken cancel) => Enabled ? _check.CheckAsync(Running, cancel) : Task.FromResult(State);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Enabled)
        {
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), _time, stoppingToken).ConfigureAwait(false);
            using var timer = new PeriodicTimer(TimeSpan.FromDays(1), _time);
            do
            {
                await CheckAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The server stops.
        }
    }

    public override void Dispose()
    {
        _check.Dispose();
        base.Dispose();
    }
}
