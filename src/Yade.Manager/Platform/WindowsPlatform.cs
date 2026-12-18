using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Yade.Manager.Core;
using Yade.Manager.Core.Mvvm;

namespace Yade.Manager.Platform;

/// <summary>"Start with Windows": one value under HKCU\…\Run, nowhere else.</summary>
public sealed class RegistryAutostart(string exePath) : IAutostart
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "YadeManager";

    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string v && v.Contains(exePath, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            key.SetValue(ValueName, $"\"{exePath}\" --tray");
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}

/// <summary>Browser, Explorer, clipboard and questions.</summary>
public sealed class WindowsShell : IShell
{
    public void OpenUrl(string url)
    {
        if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !File.Exists(url))
        {
            Directory.CreateDirectory(url);
        }

        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
    }

    public void CopyText(string text) => Clipboard.SetText(text);

    /// <summary>A console program (OpenCode) in its own window: shell execute opens a new console.</summary>
    public void Start(string program, IReadOnlyList<string> arguments, string workingDirectory)
    {
        var start = new ProcessStartInfo(program) { UseShellExecute = true, WorkingDirectory = workingDirectory };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        Process.Start(start)?.Dispose();
    }

    public bool Confirm(string question) =>
        (System.Windows.Application.Current.MainWindow is { IsVisible: true } owner
            ? MessageBox.Show(owner, question, "YADE", MessageBoxButton.YesNo, MessageBoxImage.Question)
            : MessageBox.Show(question, "YADE", MessageBoxButton.YesNo, MessageBoxImage.Question)) == MessageBoxResult.Yes;
}

/// <summary>Posts job progress to the WPF UI thread.</summary>
public sealed class WpfDispatcher(Dispatcher dispatcher) : IUiDispatcher
{
    public void Post(Action action)
    {
        if (dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }
}

/// <summary>Light or dark, as Windows' app mode says.</summary>
public static class Theme
{
    public static bool IsDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
    }

    /// <summary>Swaps the colour dictionary (the first merged dictionary of the app).</summary>
    public static void Apply(System.Windows.Application app, bool dark)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Resources.MergedDictionaries[0] = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/YadeManager;component/Themes/{(dark ? "Dark" : "Light")}.xaml"),
        };
    }
}
