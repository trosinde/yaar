using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Yade.Application;
using Yade.Manager.Core;
using Yade.Manager.Platform;
using Yade.Manager.Tray;

namespace Yade.Manager;

/// <summary>The tray app: one instance per user, keeps running in the tray when the window is closed, checks for
/// updates at start and every six hours. Start, stop, errors and updates go to the diagnostic log.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "Tray icon and single instance are disposed in ExitApp and OnExit; the application object lives as long as the process.")]
public partial class App : System.Windows.Application
{
    private SingleInstance? _instance;
    private TrayIcon? _tray;
    private TrayMenuWindow? _menu;
    private MainWindow? _main;
    private DispatcherTimer? _updateTimer;
    private DiagnosticLog _log = DiagnosticLog.ForCurrentUser("manager");

    internal MainViewModel? ViewModel { get; private set; }

    internal TrayViewModel? Tray { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            SingleInstance.SignalShow();
            Shutdown(0);
            return;
        }

        var environment = YadeEnvironment.ForCurrentUser();
        _log = new DiagnosticLog(DiagnosticLog.ResolveFolder(environment.Variables), "manager");
        _log.Prune();
        var updater = new Updater();
        _log.Info("start", $"YADE Manager {updater.CurrentVersion} ({(updater.IsInstalled ? "installed" : "portable")}) in {AppContext.BaseDirectory}, Windows {Environment.OSVersion.Version}, .NET {Environment.Version}");

        // An error in one page must not end the manager; it is logged with the full stack and shown in short.
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            _log.Error("ui", "unhandled error", args.Exception);
            MessageBox.Show(args.Exception.Message + "\n\nDetails are in the log: " + _log.Folder, "YADE", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _log.Error("crash", "unhandled error, the manager ends", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _log.Error("task", "unobserved error", args.Exception);
            args.SetObserved();
        };

        Theme.Apply(this, Theme.IsDark());
        SystemEvents.UserPreferenceChanged += (_, args) =>
        {
            if (args.Category == UserPreferenceCategory.General)
            {
                Dispatcher.BeginInvoke(() => Theme.Apply(this, Theme.IsDark()));
            }
        };

        var context = new ManagerContext(environment, new WindowsShell(), new WpfDispatcher(Dispatcher), log: _log);
        var updates = new UpdateViewModel(updater, context.Shell, () => context.Jobs.Running + RunningYade(), log: _log, jobs: context.Jobs);
        ViewModel = new MainViewModel(context, updates);
        var exe = Environment.ProcessPath ?? Path.Join(AppContext.BaseDirectory, "YadeManager.exe");
        Tray = new TrayViewModel(ViewModel, new RegistryAutostart(exe));
        _instance.Listen(() => Dispatcher.BeginInvoke(ShowMain));
        CreateTray();

        if (!e.Args.Contains("--tray"))
        {
            ShowMain();
        }

        await CheckForUpdatesAsync();
        if (updater.IsInstalled)
        {
            _updateTimer = new DispatcherTimer { Interval = UpdateViewModel.Interval };
            _updateTimer.Tick += async (_, _) => await CheckForUpdatesAsync();
            _updateTimer.Start();
        }
    }

    /// <summary>Running <c>yade.exe</c> processes of this installation: Velopack would end them during an update.</summary>
    private static int RunningYade()
    {
        var folder = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var count = 0;
        foreach (var process in System.Diagnostics.Process.GetProcessesByName("yade"))
        {
            using (process)
            {
                try
                {
                    if (process.MainModule?.FileName is { } file
                        && string.Equals(Path.GetDirectoryName(file), folder, StringComparison.OrdinalIgnoreCase))
                    {
                        count++;
                    }
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    // Another user's process or already ended.
                }
            }
        }

        return count;
    }

    private async Task CheckForUpdatesAsync()
    {
        if (ViewModel is null)
        {
            return;
        }

        await ViewModel.Updates.CheckAsync(CancellationToken.None);
        if (ViewModel.Updates.Available is not null)
        {
            _tray?.ShowBalloon("YADE update", ViewModel.Updates.Footer);
        }
    }

    private void ShowMain()
    {
        if (ViewModel is null)
        {
            return;
        }

        if (_main is null)
        {
            _main = new MainWindow { DataContext = ViewModel };
            _main.Activated += (_, _) => ViewModel.Reload();
        }

        _main.Show();
        if (_main.WindowState == WindowState.Minimized)
        {
            _main.WindowState = WindowState.Normal;
        }

        _main.Activate();
    }

    private void CreateTray()
    {
        _tray = new TrayIcon();
        _tray.OpenRequested += (_, _) => ShowMain();
        _tray.MenuRequested += (_, _) =>
        {
            Tray?.Refresh();
            _menu?.ShowAtCursor();
        };
        _menu = new TrayMenuWindow { DataContext = Tray };
        _menu.CommandChosen += (_, command) => OnTrayCommand(command);
        _menu.ProjectChosen += (_, name) =>
        {
            ShowMain();
            if (ViewModel!.Picker.Projects.FirstOrDefault(p => p.Name == name) is { } project)
            {
                ViewModel.Picker.Current = project;
            }
        };
        ViewModel!.StatusChanged += (_, _) => UpdateTrayIcon();
        UpdateTrayIcon();
    }

    private void UpdateTrayIcon()
    {
        if (ViewModel is { } vm && _tray is not null)
        {
            _tray.SetStatus(vm.Status.State, vm.Status.Tooltip);
        }
    }

    private void OnTrayCommand(TrayCommand command)
    {
        switch (command)
        {
            case TrayCommand.Open:
                ShowMain();
                break;
            case TrayCommand.ToggleAutostart:
                Tray!.Autostart = !Tray.Autostart;
                _log.Info("tray", "start with Windows " + (Tray.Autostart ? "on" : "off"));
                break;
            case TrayCommand.Exit:
                ExitApp();
                break;
        }
    }

    internal void ExitApp()
    {
        if (ViewModel is { } vm && !vm.ConfirmExit())
        {
            return;
        }

        _log.Info("stop", "exit from the tray menu");
        _updateTimer?.Stop();
        _main?.CloseForExit();
        _menu?.Close();
        _tray?.Dispose();
        _tray = null;
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
