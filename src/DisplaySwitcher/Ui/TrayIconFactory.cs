using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DisplaySwitcher.Ui;

/// <summary>Draws a small monitor glyph at runtime, so the app needs no .ico file.</summary>
internal static class TrayIconFactory
{
    public static Icon Create()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var frame = new SolidBrush(Color.FromArgb(40, 40, 40));
            using var screen = new SolidBrush(Color.FromArgb(0, 120, 215));
            g.FillRectangle(frame, 1, 3, 30, 21);
            g.FillRectangle(screen, 3, 5, 26, 17);
            g.FillRectangle(frame, 13, 24, 6, 3);
            g.FillRectangle(frame, 8, 27, 16, 3);
        }

        var handle = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(handle);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
