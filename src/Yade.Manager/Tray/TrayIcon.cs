using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using Yade.Manager.Core;
using Forms = System.Windows.Forms;

namespace Yade.Manager.Tray;

/// <summary>Notification-area icon (requirement "Tray icon"): a click shows the menu, a double-click opens the manager.
/// The glyph is the check-Y (a "Y" whose right arm runs out into a check mark, decision 63), dark on the Night Ops
/// accent tile (tray colours of docs/design/tokens.json, decision 65), with a yellow or red dot for attention and
/// error; a grey tile with a white glyph when stopped. Same geometry as <c>Assets/yade.ico</c>.</summary>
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
        old?.Dispose();
    }

    /// <summary>Shows a notification; <paramref name="open"/> runs when it is clicked.</summary>
    public void ShowBalloon(string title, string text, Action? open = null)
    {
        _balloonAction = open;
        // No stock icon: Windows then shows the tray icon, so notifications carry the check-Y too.
        _icon.ShowBalloonTip(8000, title, text, Forms.ToolTipIcon.None);
    }

    public static Icon CreateIcon(ManagerState state, int size)
    {
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            var s = size / 24f;
            var stopped = state == ManagerState.Stopped;
            var tile = stopped ? Color.FromArgb(0x8A, 0x8A, 0x8A) : Color.FromArgb(0xC6, 0xF3, 0x6B);
            using (var bg = new SolidBrush(tile))
            using (var path = Rounded(1 * s, 1 * s, 22 * s, 22 * s, 5 * s))
            {
                g.FillPath(bg, path);
            }

            using (var pen = new Pen(stopped ? Color.White : Color.FromArgb(0x0B, 0x0D, 0x12), 2.7f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                // The check-Y: the left arm and the long right arm form a check mark, the stem makes it a "Y".
                g.DrawLines(pen, [new PointF(5.8f * s, 9.6f * s), new PointF(10.6f * s, 14.2f * s), new PointF(18.8f * s, 4.8f * s)]);
                g.DrawLine(pen, 10.6f * s, 14.2f * s, 10.6f * s, 19.6f * s);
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

        using var stream = new MemoryStream(IconFile(bmp));
        return new Icon(stream);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _current?.Dispose();
    }

    /// <summary>The bitmap as a 32-bit .ico file in memory, so the icon owns its handle and no Win32 call is needed
    /// to free it.</summary>
    private static byte[] IconFile(Bitmap bmp)
    {
        var w = bmp.Width;
        var h = bmp.Height;
        var maskRow = (w + 31) / 32 * 4;
        var image = 40 + (w * h * 4) + (maskRow * h);
        using var ms = new MemoryStream(6 + 16 + image);
        using (var o = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            o.Write((short)0); // ICONDIR: reserved, type 1 = icon, one image
            o.Write((short)1);
            o.Write((short)1);
            o.Write((byte)(w >= 256 ? 0 : w)); // ICONDIRENTRY
            o.Write((byte)(h >= 256 ? 0 : h));
            o.Write((byte)0);
            o.Write((byte)0);
            o.Write((short)1);
            o.Write((short)32);
            o.Write(image);
            o.Write(6 + 16);
            o.Write(40); // BITMAPINFOHEADER, height counts colour and mask
            o.Write(w);
            o.Write(h * 2);
            o.Write((short)1);
            o.Write((short)32);
            o.Write(0);
            o.Write(w * h * 4);
            o.Write(0);
            o.Write(0);
            o.Write(0);
            o.Write(0);
            for (var y = h - 1; y >= 0; y--) // colour rows bottom-up, BGRA
            {
                for (var x = 0; x < w; x++)
                {
                    var c = bmp.GetPixel(x, y);
                    o.Write(c.B);
                    o.Write(c.G);
                    o.Write(c.R);
                    o.Write(c.A);
                }
            }

            o.Write(new byte[maskRow * h]); // AND mask unused: the alpha channel decides
        }

        return ms.ToArray();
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
}
