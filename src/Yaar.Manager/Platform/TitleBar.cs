using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Yaar.Manager.Platform;

/// <summary>The title bar in the colours of the window (owner test 19.12.2026: it was white above the dark window). Windows
/// still draws it, so moving, snapping and the window buttons stay as everywhere. Windows 11 takes the token colours;
/// Windows 10 has only its own dark title bar.</summary>
public static class TitleBar
{
    private const int UseImmersiveDarkMode = 20;
    private const int BorderColor = 34;
    private const int CaptionColor = 35;
    private const int TextColor = 36;

    /// <summary>Colours the title bar of <paramref name="window"/>; its handle must exist (SourceInitialized).</summary>
    public static void Apply(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        Set(handle, UseImmersiveDarkMode, 1);
        SetColor(CaptionColor, "WindowBgBrush");
        SetColor(TextColor, "SubtleTextBrush");
        SetColor(BorderColor, "CardBorderBrush");

        void SetColor(int attribute, string token)
        {
            if (window.TryFindResource(token) is SolidColorBrush { Color: var c })
            {
                Set(handle, attribute, c.R | (c.G << 8) | (c.B << 16));
            }
        }
    }

    /// <summary>A Windows version without the attribute answers with an error; the title bar stays as it is then.</summary>
    private static void Set(IntPtr handle, int attribute, int value) =>
        _ = DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));

    [DllImport("dwmapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
