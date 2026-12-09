using System.Runtime.InteropServices;

namespace GammaToggleApp.Services;

public sealed class GammaController : IDisposable
{
    private const int RampSize = 256;
    private readonly ushort[] _rampBuffer = new ushort[RampSize * 3];
    private bool _disposed;

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDeviceGammaRamp(IntPtr hDc, IntPtr lpRamp);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect lprcMonitor, IntPtr dwData);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoEx lpmi);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDC(string lpszDriver, string lpszDevice, IntPtr lpszOutput, IntPtr lpInitData);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr hDc);

    public bool ApplyGamma(double gamma, bool darkCornerBoost = false, int shadowBoostLevel = 50)
    {
        if (gamma <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(gamma), "Gamma must be > 0.");
        }

        FillGammaRamp(gamma, darkCornerBoost, shadowBoostLevel);
        return ApplyCurrentRamp();
    }

    public bool RestoreDefaultGamma() => ApplyGamma(1.0, false, 50);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            RestoreDefaultGamma();
        }
        catch
        {
            // Do not throw on dispose path.
        }

        _disposed = true;
    }

    private void FillGammaRamp(double gamma, bool darkCornerBoost, int shadowBoostLevel)
    {
        var intensity = Math.Clamp(shadowBoostLevel / 100.0, 0.0, 1.0);
        // Corrected formula: Math.Pow(input, 1.0 / gamma)
        // gamma > 1.0 -> brightens; gamma < 1.0 -> darkens; gamma == 1.0 -> neutral (y = x)
        var effectiveGamma = Math.Max(gamma, 0.01);

        for (var i = 0; i < RampSize; i++)
        {
            var input = i / 255.0;
            double corrected;

            if (darkCornerBoost && intensity > 0)
            {
                var standard = Math.Pow(input, 1.0 / effectiveGamma);

                if (input <= 0.48)
                {
                    var shadowFactor = Math.Sin((0.48 - input) / 0.48 * (Math.PI / 2.0));
                    var lifted = input + (Math.Sqrt(input) - input) * intensity * shadowFactor * 1.3;
                    corrected = standard * (1.0 - shadowFactor * 0.7) + lifted * (shadowFactor * 0.7);
                    corrected = Math.Max(corrected, standard);
                }
                else
                {
                    corrected = standard;
                }
            }
            else
            {
                corrected = Math.Pow(input, 1.0 / effectiveGamma);
            }

            var value = (ushort)Math.Clamp((int)(corrected * ushort.MaxValue), 0, ushort.MaxValue);

            _rampBuffer[i] = value;
            _rampBuffer[i + RampSize] = value;
            _rampBuffer[i + (RampSize * 2)] = value;
        }
    }

    private bool ApplyCurrentRamp()
    {
        var success = false;
        var handle = GCHandle.Alloc(_rampBuffer, GCHandleType.Pinned);
        try
        {
            var ptr = handle.AddrOfPinnedObject();

            // Apply to primary/default DC first
            var hdc = GetDC(IntPtr.Zero);
            if (hdc != IntPtr.Zero)
            {
                try
                {
                    if (SetDeviceGammaRamp(hdc, ptr))
                    {
                        success = true;
                    }
                }
                finally
                {
                    _ = ReleaseDC(IntPtr.Zero, hdc);
                }
            }

            // Apply to all enumerated monitors to support multi-monitor setups
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr hdcMonitor, ref Rect lprcMonitor, IntPtr dwData) =>
            {
                var mi = new MonitorInfoEx();
                mi.cbSize = Marshal.SizeOf<MonitorInfoEx>();
                if (GetMonitorInfo(hMonitor, ref mi))
                {
                    var hMonDc = CreateDC(string.Empty, mi.szDevice, IntPtr.Zero, IntPtr.Zero);
                    if (hMonDc != IntPtr.Zero)
                    {
                        try
                        {
                            if (SetDeviceGammaRamp(hMonDc, ptr))
                            {
                                success = true;
                            }
                        }
                        finally
                        {
                            DeleteDC(hMonDc);
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);
        }
        finally
        {
            handle.Free();
        }

        return success;
    }
}
