using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Yade.Manager.Core;
using Forms = System.Windows.Forms;

namespace Yade.Manager.Tray;

/// <summary>Notification-area icon (requirement "Tray icon"): a click shows the menu, a double-click opens the manager.
/// The glyph is a white "Y" on the YADE tile #3538CD, with a yellow or red dot for attention and error, grey when
/// stopped.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon = new();
    private Icon? _current;
    private Action? _balloonAction;

    public TrayIcon()
    {
        _icon.Text = TrayViewModel.AppName;
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button is Forms.MouseButtons.Right or Forms.MouseButtons.Left)
            {
                MenuRequested?.Invoke(this, EventArgs.Empty);
            }
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
            }
        };
        _icon.BalloonTipClicked += (_, _) => _balloonAction?.Invoke();
        _icon.BalloonTipClosed += (_, _) => _balloonAction = null;
        SetStatus(ManagerState.Running, TrayViewModel.AppName);
        _icon.Visible = true;
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? MenuRequested;

    public void SetStatus(ManagerState state, string tooltip)
    {
        var old = _current;
        _current = CreateIcon(state, 32);
        _icon.Icon = _current;
        _icon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        if (old is not null)
        {
            DestroyIcon(old.Handle);
            old.Dispose();
        }
    }

    /// <summary>Shows a notification; <paramref name="open"/> runs when it is clicked.</summary>
    public void ShowBalloon(string title, string text, Action? open = null)
    {
        _balloonAction = open;
        _icon.ShowBalloonTip(8000, title, text, Forms.ToolTipIcon.Info);
    }

    public static Icon CreateIcon(ManagerState state, int size)
    {
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            var s = size / 24f;
            var tile = state == ManagerState.Stopped ? Color.FromArgb(0x8A, 0x8A, 0x8A) : Color.FromArgb(0x35, 0x38, 0xCD);
            using (var bg = new SolidBrush(tile))
            using (var path = Rounded(1 * s, 1 * s, 22 * s, 22 * s, 5 * s))
            {
                g.FillPath(bg, path);
            }

            using (var font = new Font("Segoe UI", 15 * s, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var white = new SolidBrush(Color.White))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("Y", font, white, new RectangleF(0, 0.5f * s, 24 * s, 24 * s), format);
            }

            if (state is ManagerState.Attention or ManagerState.Error)
            {
                var color = state == ManagerState.Attention ? Color.FromArgb(0xE3, 0xB1, 0x00) : Color.FromArgb(0xC4, 0x2B, 0x1C);
                using var dot = new SolidBrush(color);
                using var ring = new Pen(Color.White, 1.2f * s);
                g.FillEllipse(dot, 16 * s, 0, 8 * s, 8 * s);
                g.DrawEllipse(ring, 16 * s, 0, 8 * s, 8 * s);
            }
        }

        return Icon.FromHandle(bmp.GetHicon());
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        if (_current is not null)
        {
            DestroyIcon(_current.Handle);
            _current.Dispose();
        }
    }

    private static GraphicsPath Rounded(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        p.AddArc(x, y, 2 * r, 2 * r, 180, 90);
        p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
        p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90);
        p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
        p.CloseFigure();
        return p;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
