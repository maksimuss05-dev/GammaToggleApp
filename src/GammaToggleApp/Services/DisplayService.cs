using System.Runtime.InteropServices;
using PixelPoint = System.Drawing.Point;
using PixelRect = System.Drawing.Rectangle;
using Screen = System.Windows.Forms.Screen;

namespace GammaToggleApp.Services;

internal sealed record DisplayInfo(string Id, string DeviceName, string Name, int Number,
    PixelRect Bounds, PixelRect WorkingArea, uint DpiX, uint DpiY)
{
    public string Label => $"Монитор {Number} ({Bounds.Width}×{Bounds.Height})";
    public string Details => $"{Name} · {DpiX}×{DpiY} DPI";
}

internal static class DisplayService
{
    internal static DisplayInfo[] Enumerate()
    {
        var screens = Screen.AllScreens.OrderBy(screen => screen.DeviceName, StringComparer.OrdinalIgnoreCase).ToArray();
        return screens.Select((screen, index) =>
        {
            var deviceName = screen.DeviceName;
            var monitor = FindActiveMonitor(deviceName);
            var id = !string.IsNullOrWhiteSpace(monitor.DeviceId) ? monitor.DeviceId : deviceName;
            var name = !string.IsNullOrWhiteSpace(monitor.Description) ? monitor.Description : deviceName;
            var monitorHandle = MonitorFromPoint(screen.Bounds.Location, 2);
            var (dpiX, dpiY) = MonitorDpi(monitorHandle);
            var number = deviceName.StartsWith(@"\\.\DISPLAY", StringComparison.OrdinalIgnoreCase) &&
                         int.TryParse(deviceName.AsSpan(11), out var parsed) ? parsed : index + 1;
            return new DisplayInfo(id, deviceName, name, number, screen.Bounds, screen.WorkingArea, dpiX, dpiY);
        }).OrderBy(screen => screen.Number).ToArray();
    }

    private static DisplayDevice FindActiveMonitor(string deviceName)
    {
        var first = default(DisplayDevice);
        for (uint index = 0; ; index++)
        {
            var monitor = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            if (!EnumDisplayDevices(deviceName, index, ref monitor, 1))
            {
                return first;
            }

            if ((monitor.StateFlags & 1) != 0)
            {
                return monitor;
            }

            if (index == 0)
            {
                first = monitor;
            }
        }
    }

    internal static Screen GetScreen(IntPtr window) => Screen.FromHandle(window);

    internal static PixelRect ForegroundBounds() => GetScreen(GetForegroundWindow()).Bounds;

    internal static bool IsForegroundFullScreen()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || window == GetDesktopWindow() || window == GetShellWindow() ||
            WindowBounds(window) is not { } bounds)
        {
            return false;
        }

        var screen = GetScreen(window).Bounds;
        return bounds.Contains(screen);
    }

    internal static PixelRect? WindowBounds(IntPtr window) =>
        GetWindowRect(window, out var bounds) && bounds.Right > bounds.Left && bounds.Bottom > bounds.Top
            ? PixelRect.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom)
            : null;

    internal static (uint X, uint Y) DpiAt(PixelPoint point) => MonitorDpi(MonitorFromPoint(point, 2));

    private static (uint X, uint Y) MonitorDpi(IntPtr monitor) =>
        GetDpiForMonitor(monitor, 0, out var x, out var y) == 0 ? (x, y) : (96u, 96u);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice display, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(PixelPoint point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    internal static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }
}
