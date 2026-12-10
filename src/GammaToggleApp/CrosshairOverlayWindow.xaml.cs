using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using GammaToggleApp.Models;
using GammaToggleApp.Services;

namespace GammaToggleApp;

public partial class CrosshairOverlayWindow : Window
{
    public CrosshairOverlayWindow()
    {
        InitializeComponent();
        Reticle.PhysicalPixels = true;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        const int flags = 0x20 | 0x80 | 0x08000000; // TRANSPARENT | TOOLWINDOW | NOACTIVATE
        SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | flags);
    }

    internal void Update(CrosshairSettings settings, BitmapSource? png) => Reticle.Update(settings, png);

    internal void Present(DisplayInfo? target, CrosshairSettings settings)
    {
        var bounds = target?.Bounds ?? DisplayService.ForegroundBounds();
        var size = (int)Math.Max(2, Math.Ceiling(Reticle.Extent / 2) * 2);
        var x = bounds.Left + (bounds.Width - size) / 2 + settings.OffsetX;
        var y = bounds.Top + (bounds.Height - size) / 2 + settings.OffsetY;
        var helper = new WindowInteropHelper(this);
        var handle = helper.EnsureHandle();
        var rect = new System.Drawing.Rectangle(x,y,size,size);
        if (DisplayService.WindowBounds(handle) != rect)
            SetWindowPos(handle, new IntPtr(-1), x,y,size,size,0x10);
        if (!IsVisible)
        {
            Show();
            SetWindowPos(handle, new IntPtr(-1), x,y,size,size,0x10);
        }
    }

    [DllImport("user32.dll", EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll", EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
}
