using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace GammaToggleApp.Utils;

public static class TrayIconFactory
{
    public static Icon Create()
    {
        using var bitmap = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);

            using var outerBrush = new SolidBrush(Color.FromArgb(0x7C, 0x4D, 0xFF));
            graphics.FillEllipse(outerBrush, 2, 2, 28, 28);

            using var innerBrush = new SolidBrush(Color.FromArgb(0xB3, 0x88, 0xFF));
            graphics.FillEllipse(innerBrush, 8, 8, 16, 16);

            using var coreBrush = new SolidBrush(Color.FromArgb(0xE8, 0xE6, 0xF0));
            graphics.FillEllipse(coreBrush, 12, 12, 8, 8);
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var icon = Icon.FromHandle(handle);
            return (Icon)icon.Clone();
        }
        finally
        {
            _ = DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);
}
