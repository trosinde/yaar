using System.Globalization;
using Yaar.Application;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>The update feed as the view model needs it; the WPF project wraps Velopack's <c>UpdateManager</c>.</summary>
public interface IUpdateSource
{
    /// <summary>The running version, for example "0.4.0".</summary>
    string CurrentVersion { get; }

    /// <summary>False for the zip and for builds started from the source tree ("Portable").</summary>
    bool IsInstalled { get; }

    /// <summary>The newer version on the feed, or null.</summary>
    Task<string?> CheckAsync(bool prerelease, CancellationToken cancel);

    /// <summary>Downloads the update (progress in percent), then installs it and restarts the manager.</summary>
    Task ApplyAsync(IProgress<int>? progress, CancellationToken cancel);
}

/// <summary>"About and updates" and the footer of the navigation (requirements "Updates" and "Update schedule and
/// channel"): check at start and every six hours, ask before installing, wait while manager jobs or installed
/// <c>yaar.exe</c> processes run.</summary>
public sealed class UpdateViewModel : ObservableObject
{
    /// <summary>How often the manager looks for a new version.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    private readonly IUpdateSource _source;
    private readonly IShell _shell;
    private readonly Func<int> _busy;
    private readonly DiagnosticLog? _log;
    private readonly JobRegistry? _jobs;
    private string? _available;
    private bool _failed;
    private bool _checking;
    private bool _prerelease;

    /// <summary>Creates the update page for the given update source.</summary>
    /// <param name="busy">Running manager jobs plus running <c>yaar.exe</c> processes of the installation.</param>
    /// <param name="jobs">When given, the download and install run as a job with the percentage as its step.</param>
    public UpdateViewModel(IUpdateSource source, IShell shell, Func<int> busy, bool prerelease = false, DiagnosticLog? log = null, JobRegistry? jobs = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
        _shell = shell;
        _busy = busy;
        _prerelease = prerelease;
        _log = log;
        _jobs = jobs;
        OpenLogsCommand = new RelayCommand(() => _shell.OpenUrl(_log!.Folder), () => _log is not null);
        CheckCommand = new AsyncCommand(() => CheckAsync(CancellationToken.None), () => _source.IsInstalled && !_checking);
        UpdateCommand = new AsyncCommand(() => UpdateAsync(CancellationToken.None), () => _available is not null);
    }

    public string CurrentVersion => _source.CurrentVersion;

    /// <summary>"v0.4.0 · up to date", "v0.4.0 · Update to 0.5.0 available", "v0.4.0 · Updates: error" or
    /// "v0.4.0 · Portable".</summary>
    public string Footer => "v" + _source.CurrentVersion + " · " + (
        !_source.IsInstalled ? "Portable"
        : _failed ? "Updates: error"
        : _available is { } version ? "Update to " + version + " available"
        : "up to date");

    public string? Available
    {
        get => _available;
        private set
        {
            if (Set(ref _available, value))
            {
                OnPropertyChanged(nameof(Footer));
                UpdateCommand.Refresh();
            }
        }
    }

    /// <summary>Also offer prereleases (channel setting).</summary>
    public bool Prerelease
    {
        get => _prerelease;
        set => Set(ref _prerelease, value);
    }

    public AsyncCommand CheckCommand { get; }

    public AsyncCommand UpdateCommand { get; }

    /// <summary>"Open log folder" in "About and updates".</summary>
    public RelayCommand OpenLogsCommand { get; }

    /// <summary>Where the diagnostic log is written.</summary>
    public string LogFolder => _log?.Folder ?? "";

    /// <summary>The question before installing.</summary>
    public string UpdateQuestion(string version) =>
        $"YAAR {version} is available (installed: {_source.CurrentVersion}). Update now? The manager restarts.";

    /// <summary>The question while work is running.</summary>
    public static string BusyQuestion(int running) =>
        string.Create(CultureInfo.InvariantCulture, $"{running} runs in progress – update when they are done?");

    /// <summary>Looks for a new version; a portable build never does.</summary>
    public async Task CheckAsync(CancellationToken cancel)
    {
        if (!_source.IsInstalled || _checking)
        {
            return;
        }

        _checking = true;
        CheckCommand.Refresh();
        try
        {
            Available = await _source.CheckAsync(_prerelease, cancel);
            SetFailed(false);
            if (_available is not null)
            {
                _log?.Info("update", $"{_available} available (installed {_source.CurrentVersion}, prerelease channel {_prerelease})");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or IOException or TaskCanceledException)
        {
            _log?.Warning("update", "update check failed", ex);
            SetFailed(true);
        }
        finally
        {
            _checking = false;
            CheckCommand.Refresh();
        }
    }

    /// <summary>Asks, waits for running work when the user wants that, then installs. Returns false when the user said
    /// no.</summary>
    public async Task<bool> UpdateAsync(CancellationToken cancel, TimeSpan? poll = null)
    {
        if (_available is not { } version || !_shell.Confirm(UpdateQuestion(version)))
        {
            _log?.Info("update", "update declined");
            return false;
        }

        var running = _busy();
        if (running > 0)
        {
            if (!_shell.Confirm(BusyQuestion(running)))
            {
                _log?.Info("update", string.Create(CultureInfo.InvariantCulture, $"update postponed, {running} runs in progress"));
                return false;
            }

            _log?.Info("update", string.Create(CultureInfo.InvariantCulture, $"update waits for {running} runs"));

            while (_busy() > 0)
            {
                await Task.Delay(poll ?? TimeSpan.FromSeconds(5), cancel);
            }
        }

        _log?.Info("update", $"installing {version} (installed {_source.CurrentVersion})");
        try
        {
            if (_jobs is null)
            {
                await _source.ApplyAsync(null, cancel);
            }
            else
            {
                var source = _source;
                await _jobs.Run("Update to " + version, (step, token) =>
                {
                    step.Report("downloading …");
                    using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancel, token);
                    source.ApplyAsync(new Percent(step), linked.Token).GetAwaiter().GetResult();
                    return true;
                });
            }
        }
        catch (Exception ex)
        {
            _log?.Error("update", "installing " + version + " failed", ex);
            throw;
        }

        return true;
    }

    private void SetFailed(bool failed)
    {
        if (_failed != failed)
        {
            _failed = failed;
            OnPropertyChanged(nameof(Footer));
        }
    }

    /// <summary>"downloading 45 %", then "installing …" at 100 %.</summary>
    private sealed class Percent(JobReporter step) : IProgress<int>
    {
        public void Report(int value) =>
            step.Report(value >= 100 ? "installing …" : string.Create(CultureInfo.InvariantCulture, $"downloading {value} %"), value / 100.0);
    }
}
