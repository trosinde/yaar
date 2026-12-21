using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Velopack;
using Yaar.Application;
using Yaar.Manager.Platform;

namespace Yaar.Manager;

public static class Program
{
    /// <summary>Velopack runs first: during install, update and uninstall it starts the exe with special arguments,
    /// runs the hook and exits before any window appears (requirement "One installer"). The hooks put <c>yaar</c> on
    /// the PATH, install the skills and the autostart entry, and remove them again on uninstall; the data folder
    /// stays. Every step goes to the diagnostic log.</summary>
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build()
            .OnAfterInstallFastCallback(version => InstallHooks.AfterInstall(version.ToString(), firstInstall: true))
            .OnAfterUpdateFastCallback(version => InstallHooks.AfterInstall(version.ToString(), firstInstall: false))
            .OnBeforeUninstallFastCallback(version => InstallHooks.BeforeUninstall(version.ToString()))
            .SetArgs(args)
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}

/// <summary>What the installer does besides copying files. The folder is the one Velopack keeps for the current
/// version (<c>%LOCALAPPDATA%\YaarManager\current</c>, after an update from YADE still <c>Yade\current</c>), so the PATH entry survives updates.</summary>
internal static class InstallHooks
{
    private static string AppFolder => AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

    private static string ManagerExe => Environment.ProcessPath ?? Path.Join(AppFolder, "YaarManager.exe");

    public static void AfterInstall(string version, bool firstInstall)
    {
        var log = DiagnosticLog.ForCurrentUser("install");
        Step(log, $"{(firstInstall ? "install" : "update")} {version}: PATH", () =>
        {
            var install = InstallService.ForCurrentUser();
            if (!install.PathContains(AppFolder))
            {
                install.AddToPath(AppFolder);
            }
        });
        // Every assistant folder that has the YAAR skills gets the new ones (change add-assistant-setup); OpenCode's always.
        Step(log, $"{(firstInstall ? "install" : "update")} {version}: skills",
            () => new AssistantSetupService(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.Join(AppFolder, "skills")).UpdateWhereSetUp());
        if (firstInstall)
        {
            Step(log, $"install {version}: start with Windows", () => new RegistryAutostart(ManagerExe).SetEnabled(true));
        }

        Step(log, $"{(firstInstall ? "install" : "update")} {version}: refresh icons", RefreshShellIcons);
    }

    public static void BeforeUninstall(string version)
    {
        var log = DiagnosticLog.ForCurrentUser("install");
        Step(log, $"uninstall {version}: PATH", () => InstallService.ForCurrentUser().RemoveFromPath(AppFolder));
        Step(log, $"uninstall {version}: start with Windows", () => new RegistryAutostart(ManagerExe).SetEnabled(false));
        Step(log, $"uninstall {version}: skills", () => new AssistantSetupService(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.Join(AppFolder, "skills")).RemoveEverywhere());
        log.Info("install", "data folder kept: " + Path.GetDirectoryName(log.Folder));
    }

    /// <summary>Explorer caches icons per path: after an update the start menu and taskbar shortcuts point to the same
    /// <c>current\YaarManager.exe</c> and keep showing the old icon. <c>ie4uinit.exe -show</c> makes Explorer reload
    /// them (Windows 10 and 11); best effort, at most ten seconds.</summary>
    private static void RefreshShellIcons()
    {
        var tool = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.System), "ie4uinit.exe");
        if (!File.Exists(tool))
        {
            return;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(tool, "-show") { UseShellExecute = false, CreateNoWindow = true });
            process?.WaitForExit(TimeSpan.FromSeconds(10));
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException("ie4uinit.exe could not run: " + ex.Message, ex);
        }
    }

    /// <summary>A failed step is logged and does not stop the others or the installer.</summary>
    private static void Step(DiagnosticLog log, string what, Action step)
    {
        try
        {
            step();
            log.Info("install", what + ": done");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
        {
            log.Error("install", what + ": failed", ex);
        }
    }
}
