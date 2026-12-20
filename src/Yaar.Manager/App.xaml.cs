using System.IO;
using System.Windows;
using System.Windows.Threading;
using Yaar.Application;
using Yaar.Manager.Core;
using Yaar.Manager.Platform;
using Yaar.Manager.Tray;

namespace Yaar.Manager;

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
    private DispatcherTimer? _automationTimer;
    private DiagnosticLog _log = DiagnosticLog.ForCurrentUser("manager");

    internal MainViewModel? ViewModel { get; private set; }

    internal TrayViewModel? Tray { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var scheduled = e.Args.Contains("--run-scheduled");
        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            // A running manager takes over: it opens its window or runs the scheduled automation.
            SingleInstance.Signal(scheduled ? SingleInstance.RunScheduledMessage : SingleInstance.ShowMessage);
            Shutdown(0);
            return;
        }

        // Data of an installed YADE comes along before anything reads or writes the data folder (decision 94).
        var adopted = FormerData.Adopt();
        var environment = YaarEnvironment.ForCurrentUser();
        _log = new DiagnosticLog(DiagnosticLog.ResolveFolder(environment.Variables), "manager");
        _log.Prune();
        var updater = new Updater();
        _log.Info("start", $"YAAR Manager {updater.CurrentVersion} ({(updater.IsInstalled ? "installed" : "portable")}) in {AppContext.BaseDirectory}, Windows {Environment.OSVersion.Version}, .NET {Environment.Version}");

        foreach (var line in adopted.Lines)
        {
            _log.Info("data", line);
        }

        // An error in one page must not end the manager; it is logged with the full stack and shown in short.
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            _log.Error("ui", "unhandled error", args.Exception);
            MessageBox.Show(args.Exception.Message + "\n\nDetails are in the log: " + _log.Folder, "YAAR", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _log.Error("crash", "unhandled error, the manager ends", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _log.Error("task", "unobserved error", args.Exception);
            args.SetObserved();
        };

        // Night Ops is dark only (decision 65): no theme switch with the Windows app mode.
        WheelToPage.Register();
        ClickSelects.Register();

        var context = new ManagerContext(environment, new WindowsShell(), new WpfDispatcher(Dispatcher), log: _log);
        var updates = new UpdateViewModel(updater, context.Shell, () => context.Jobs.Running + RunningYaar(), log: _log, jobs: context.Jobs);
        var main = new MainViewModel(context, updates);
        ViewModel = main;
        var exe = Environment.ProcessPath ?? Path.Join(AppContext.BaseDirectory, "YaarManager.exe");
        var autostart = new RegistryAutostart(exe);
        if (updater.IsInstalled && autostart.AdoptFormer())
        {
            _log.Info("data", "start with Windows taken over from YADE");
        }

        Tray = new TrayViewModel(ViewModel, autostart);
        _instance.Listen(message => Dispatcher.BeginInvoke(() =>
        {
            if (message == SingleInstance.RunScheduledMessage)
            {
                _ = main.Automation.RunAsync("scheduled");
            }
            else
            {
                ShowMain();
            }
        }));
        CreateTray();
        context.Notifier = new TrayNotifier(_tray!, Dispatcher);
        context.ScheduledTasks = new WindowsScheduledTasks(exe);
        if (updater.IsInstalled && FormerData.Exists && main.Automation.Settings.Scheduled)
        {
            _ = RenewScheduledTasksAsync(main.Automation);
        }

        if (!e.Args.Contains("--tray") && !scheduled)
        {
            ShowMain();
        }

        // Polling and the daily statistics (change add-manager-automation, design D4).
        _automationTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _automationTimer.Tick += (_, _) => main.Automation.Tick(DateTimeOffset.Now);
        _automationTimer.Start();
        if (scheduled)
        {
            _log.Info("automation", "started by the task scheduler");
            _ = main.Automation.RunAsync("scheduled");
        }

        await CheckForUpdatesAsync();
        if (updater.IsInstalled)
        {
            _updateTimer = new DispatcherTimer { Interval = UpdateViewModel.Interval };
            _updateTimer.Tick += async (_, _) => await CheckForUpdatesAsync();
            _updateTimer.Start();
        }
    }

    /// <summary>The tasks YADE put into the task scheduler start a program that no longer exists; the same times are set
    /// again for this one (decision 94).</summary>
    private async Task RenewScheduledTasksAsync(AutomationController automation)
    {
        try
        {
            if (await Task.Run(WindowsScheduledTasks.HasFormer))
            {
                automation.Save(automation.Settings);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            _log.Error("automation", "the scheduled run of YADE could not be taken over; save Settings › Automation and posting once", ex);
        }
    }

    /// <summary>Running <c>yaar.exe</c> processes of this installation: Velopack would end them during an update.</summary>
    private static int RunningYaar()
    {
        var folder = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var count = 0;
        foreach (var process in System.Diagnostics.Process.GetProcessesByName("yaar"))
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
            _tray?.ShowBalloon("YAAR update", ViewModel.Updates.Footer);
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
            case TrayCommand.GoThroughFindings:
                ShowMain();
                Tray!.GoThroughFindings();
                break;
            case TrayCommand.RunReview:
                ShowMain();
                Tray!.RunReviewNow();
                break;
            case TrayCommand.RunAutomation:
                _ = Tray!.RunNow();
                break;
            case TrayCommand.TogglePause:
                Tray!.TogglePause();
                Tray.Refresh();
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
        _automationTimer?.Stop();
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
