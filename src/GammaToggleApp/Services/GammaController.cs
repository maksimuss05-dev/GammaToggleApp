using System.Runtime.InteropServices;
using GammaToggleApp.Models;

namespace GammaToggleApp.Services;

public sealed class GammaController : IDisposable
{
    private static readonly ushort[] NeutralRamp = CreateNeutralRamp();
    private readonly ushort[] _ramp = new ushort[GammaRamp.Length];
    private readonly Dictionary<string, IntPtr> _contexts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _modifiedDisplays = new(StringComparer.OrdinalIgnoreCase);
    private string[] _targets = [];
    private RampSettings? _cachedSettings;
    private bool _disposed;

    internal void ConfigureDisplays(IReadOnlyList<DisplayInfo> displays, string? deviceName, bool topologyChanged)
    {
        var targets = displays
            .Where(display => deviceName is null || string.Equals(display.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
            .Select(display => display.DeviceName)
            .ToArray();

        var leaving = _targets.Except(targets, StringComparer.OrdinalIgnoreCase).ToArray();
        if (topologyChanged)
        {
            // Windows can invalidate display contexts after a topology or mode change.
            ReleaseContexts();
        }

        // Keep failed restores pending until that display is available again.
        var restore = _modifiedDisplays.Where(name =>
            !targets.Contains(name, StringComparer.OrdinalIgnoreCase) &&
            displays.Any(display => string.Equals(display.DeviceName, name, StringComparison.OrdinalIgnoreCase))).ToArray();
        RestoreModifiedDisplays(restore);
        foreach (var name in leaving.Concat(restore))
        {
            ReleaseContext(name);
        }

        _targets = targets;
    }

    public bool ApplyGamma(double gamma, bool darkCornerBoost = false, int shadowBoostLevel = 50, ColorCorrection? color = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!double.IsFinite(gamma) || gamma <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(gamma), "Gamma must be > 0.");
        }

        var settings = new RampSettings(gamma, darkCornerBoost ? Math.Clamp(shadowBoostLevel, 0, 100) : 0,
            (color ?? ColorCorrection.Neutral).Normalize());
        if (settings == new RampSettings(1.0, 0, ColorCorrection.Neutral))
        {
            return RestoreDefaultGamma();
        }

        if (_cachedSettings != settings)
        {
            GammaRamp.Fill(_ramp, gamma, settings.Boost > 0, settings.Boost, settings.Color);
            _cachedSettings = settings;
        }

        return ApplyRamp(_ramp, _targets, isNeutral: false);
    }

    public bool RestoreDefaultGamma() => ApplyRamp(NeutralRamp, _targets, isNeutral: true);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            RestoreModifiedDisplays(_modifiedDisplays.ToArray());
        }
        finally
        {
            ReleaseContexts();
            _disposed = true;
        }
    }

    private void RestoreModifiedDisplays(string[] devices)
    {
        if (devices.Length > 0)
        {
            ApplyRamp(NeutralRamp, devices, isNeutral: true);
        }
    }

    private bool ApplyRamp(ushort[] ramp, string[] devices, bool isNeutral)
    {
        if (devices.Length == 0)
        {
            return false;
        }

        var result = true;
        var pinned = GCHandle.Alloc(ramp, GCHandleType.Pinned);
        try
        {
            var pointer = pinned.AddrOfPinnedObject();
            foreach (var device in devices)
            {
                if (!_contexts.TryGetValue(device, out var dc))
                {
                    dc = CreateDC("DISPLAY", device, IntPtr.Zero, IntPtr.Zero);
                    if (dc != IntPtr.Zero)
                    {
                        _contexts.Add(device, dc);
                    }
                }

                if (dc == IntPtr.Zero || !SetDeviceGammaRamp(dc, pointer))
                {
                    result = false;
                    continue;
                }

                if (isNeutral)
                {
                    _modifiedDisplays.Remove(device);
                }
                else
                {
                    _modifiedDisplays.Add(device);
                }
            }
        }
        finally
        {
            pinned.Free();
        }

        return result;
    }

    private void ReleaseContext(string device)
    {
        if (_contexts.Remove(device, out var dc))
        {
            _ = DeleteDC(dc);
        }
    }

    private void ReleaseContexts()
    {
        foreach (var dc in _contexts.Values)
        {
            _ = DeleteDC(dc);
        }
        _contexts.Clear();
    }

    private static ushort[] CreateNeutralRamp()
    {
        var ramp = new ushort[GammaRamp.Length];
        GammaRamp.Fill(ramp, 1.0, false, 0, ColorCorrection.Neutral);
        return ramp;
    }

    private readonly record struct RampSettings(double Gamma, int Boost, ColorCorrection Color);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateDC(string driver, string device, IntPtr output, IntPtr initData);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDeviceGammaRamp(IntPtr dc, IntPtr ramp);
}
