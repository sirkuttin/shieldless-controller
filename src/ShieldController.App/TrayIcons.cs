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
            // Same drawing as assets/app.ico. Winding fill so the overlapping shapes merge instead of cancelling out.
            using var body = new GraphicsPath(FillMode.Winding);
            body.AddEllipse(2, 13, 11, 15);      // left grip
            body.AddEllipse(19, 13, 11, 15);     // right grip
            body.AddArc(2, 7, 10, 10, 180, 90);  // rounded body
            body.AddArc(20, 7, 10, 10, 270, 90);
            body.AddArc(20, 13, 10, 10, 0, 90);
            body.AddArc(2, 13, 10, 10, 90, 90);
            body.CloseFigure();
            using var fill = new SolidBrush(connected ? Connected : Idle);
            g.FillPath(fill, body);
            using var dark = new SolidBrush(Color.FromArgb(0x20, 0x20, 0x20));
            g.FillRectangle(dark, 6, 13, 6, 2);  // d-pad
            g.FillRectangle(dark, 8, 11, 2, 6);
            g.FillEllipse(dark, 20, 10, 3, 3);   // face buttons
            g.FillEllipse(dark, 23, 13, 3, 3);
            g.FillEllipse(dark, 17, 13, 3, 3);
            g.FillEllipse(dark, 20, 16, 3, 3);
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
