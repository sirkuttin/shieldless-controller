using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ShieldController.App;

/// <summary>Draws the tray icon: a gamepad silhouette, NVIDIA green when a controller is connected, grey otherwise.</summary>
internal static class TrayIcons
{
    private static readonly Color Connected = Color.FromArgb(0x76, 0xB9, 0x00);
    private static readonly Color Idle = Color.FromArgb(0x9A, 0x9A, 0x9A);

    public static Icon Create(bool connected)
    {
        int size = SystemInformation.SmallIconSize.Width * 2;
        using var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size / 32f, size / 32f);
            using var body = new GraphicsPath();
            body.AddEllipse(1, 9, 14, 18);   // left grip
            body.AddEllipse(17, 9, 14, 18);  // right grip
            body.AddRectangle(new RectangleF(7, 8, 18, 12));
            using var fill = new SolidBrush(connected ? Connected : Idle);
            g.FillPath(fill, body);
            using var hole = new SolidBrush(Color.FromArgb(0x20, 0x20, 0x20));
            g.FillEllipse(hole, 6, 12, 5, 5);   // left stick
            g.FillEllipse(hole, 21, 12, 5, 5);  // right stick
        }
        nint handle = bitmap.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(handle).Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint handle);
}
