using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GammaToggleApp.Models;
using GammaToggleApp.Services;

namespace GammaToggleApp;

public partial class OsdOverlayWindow : Window
{
    private const int ExtendedStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoActivate = 0x0010;
    private static readonly IntPtr HwndTopmost = new(-1);

    public OsdOverlayWindow() => InitializeComponent();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLong(handle, ExtendedStyle);
        _ = SetWindowLong(handle, ExtendedStyle, style | WsExTransparent | WsExToolWindow | WsExNoActivate);
    }

    internal void ShowMessage(string message, DisplayInfo? display, OsdSettings settings)
    {
        var bounds = display?.Bounds ?? DisplayService.ForegroundBounds();
        BeginAnimation(OpacityProperty, null);
        MessageText.Text = message;
        (MessageText.FontSize, MessagePanel.Padding) = settings.Size switch
        {
            OsdSize.Compact => (12, new Thickness(10, 6, 10, 6)),
            OsdSize.Large => (20, new Thickness(20, 12, 20, 12)),
            _ => (14, new Thickness(14, 8, 14, 8))
        };
        if (!IsVisible)
        {
            Show();
        }

        var handle = new WindowInteropHelper(this).Handle;
        var dpi = VisualTreeHelper.GetDpi(this);
        Position(handle, bounds, settings.Position);
        if (!VisualTreeHelper.GetDpi(this).Equals(dpi))
        {
            Position(handle, bounds, settings.Position);
        }

        var duration = TimeSpan.FromSeconds(settings.Duration);
        var opacity = settings.Opacity / 100.0;
        var fade = new DoubleAnimationUsingKeyFrames
        {
            KeyFrames =
            {
                new LinearDoubleKeyFrame(0, TimeSpan.Zero),
                new LinearDoubleKeyFrame(opacity, TimeSpan.FromMilliseconds(120)),
                new LinearDoubleKeyFrame(opacity, duration - TimeSpan.FromMilliseconds(220)),
                new LinearDoubleKeyFrame(0, duration)
            }
        };
        fade.Completed += (_, _) => HideMessage();
        BeginAnimation(OpacityProperty, fade);
    }

    public void HideMessage()
    {
        BeginAnimation(OpacityProperty, null);
        Hide();
    }

    private void Position(IntPtr handle, System.Drawing.Rectangle bounds, OsdPosition position)
    {
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        var width = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        var height = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
        var marginX = (int)Math.Round(20 * dpi.DpiScaleX);
        var marginY = (int)Math.Round(20 * dpi.DpiScaleY);
        var x = position switch
        {
            OsdPosition.TopLeft or OsdPosition.BottomLeft => bounds.Left + marginX,
            OsdPosition.TopCenter => bounds.Left + (bounds.Width - width) / 2,
            _ => bounds.Right - width - marginX
        };
        var y = position is OsdPosition.BottomLeft or OsdPosition.BottomRight
            ? bounds.Bottom - height - marginY
            : bounds.Top + marginY;
        _ = SetWindowPos(handle, HwndTopmost, x, y, 0, 0, SwpNoSize | SwpNoActivate);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
}
