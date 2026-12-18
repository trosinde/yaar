using System.IO;
using Velopack;
using Velopack.Sources;
using Yade.Manager.Core;

namespace Yade.Manager;

/// <summary>Updates from the GitHub releases of trosinde/yade (requirement "Updates"). Only the copy the setup installed
/// updates itself; the zip and development builds are "Portable". One update brings manager, <c>yade.exe</c> and skills.</summary>
public sealed class Updater : IUpdateSource
{
    public const string Repository = "https://github.com/trosinde/yade";

    private UpdateManager? _manager;
    private UpdateInfo? _pending;
    private bool _prerelease;

    public Updater()
    {
        try
        {
            _prerelease = CurrentVersion.Contains('-', StringComparison.Ordinal);
            _manager = Create(_prerelease);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _manager = null;
        }
    }

    public bool IsInstalled => _manager is not null;

    /// <summary>The version of this build, e.g. 0.4.0 or 0.4.0-rc.1.</summary>
    public string CurrentVersion
    {
        get
        {
            var info = typeof(Updater).Assembly
                .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
                .FirstOrDefault()?.InformationalVersion ?? "0.0.0";
            var plus = info.IndexOf('+', StringComparison.Ordinal);
            return plus < 0 ? info : info[..plus];
        }
    }

    public async Task<string?> CheckAsync(bool prerelease, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if (_manager is null)
        {
            return null;
        }

        if (prerelease != _prerelease)
        {
            _prerelease = prerelease;
            _manager = Create(prerelease) ?? _manager;
        }

        _pending = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
        return _pending?.TargetFullRelease.Version.ToString();
    }

    /// <summary>Downloads the pending update, then swaps the files and restarts the manager in the tray.</summary>
    public async Task ApplyAsync(CancellationToken cancel)
    {
        if (_manager is null || _pending is null)
        {
            return;
        }

        cancel.ThrowIfCancellationRequested();
        await _manager.DownloadUpdatesAsync(_pending).ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        _manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease, ["--tray"]);
    }

    private static UpdateManager? Create(bool prerelease)
    {
        var manager = new UpdateManager(new GithubSource(Repository, null, prerelease));
        return manager.IsInstalled && !manager.IsPortable ? manager : null;
    }
}
