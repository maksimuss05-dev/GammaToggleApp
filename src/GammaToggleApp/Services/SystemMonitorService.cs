using System.Diagnostics;
using System.Runtime.InteropServices;
using Timer = System.Threading.Timer;

namespace GammaToggleApp.Services;

public sealed class SystemMonitorService : IDisposable
{
    private const string GpuCategory = "GPU Engine";
    private const string GpuCounterName = "Utilization Percentage";
    private const int SampleIntervalMs = 1500;
    private const int GpuCacheIntervalMs = 30000;
    private readonly Timer _timer;
    private readonly object _gate = new();
    private readonly Dictionary<string, PerformanceCounter> _gpuCounters = new(StringComparer.OrdinalIgnoreCase);
    private readonly PerformanceCounterCategory _gpuCategory = new(GpuCategory);
    private bool _enabled;
    private bool _sampling;
    private bool _disposed;
    private int _generation;
    private long _nextGpuRefresh;
    private ulong _previousIdle;
    private ulong _previousTotal;
    private static readonly uint MemoryStatusSize = (uint)Marshal.SizeOf<MemoryStatus>();

    public event Action<double, double, double?>? StatsUpdated;

    public SystemMonitorService() => _timer = new Timer(Sample, null, Timeout.Infinite, Timeout.Infinite);

    public void Resume()
    {
        lock (_gate)
        {
            if (_disposed || _enabled)
            {
                return;
            }

            _enabled = true;
            if (!_sampling)
            {
                _timer.Change(0, Timeout.Infinite);
            }
        }
    }

    public void Pause()
    {
        lock (_gate)
        {
            if (_disposed || !_enabled)
            {
                return;
            }

            _enabled = false;
            _generation++;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
            if (!_sampling)
            {
                ReleaseCounters();
            }
        }
    }

    private void Sample(object? state)
    {
        int generation;
        lock (_gate)
        {
            if (!_enabled || _sampling || _disposed)
            {
                return;
            }

            _sampling = true;
            generation = _generation;
        }

        double cpu = 0;
        double ram = 0;
        double? gpu = null;
        try
        {
            cpu = GetCpuUsage();
            ram = GetRamUsage();
            gpu = GetGpuUsage();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
        finally
        {
            lock (_gate)
            {
                _sampling = false;
                if (_enabled && !_disposed)
                {
                    var currentSample = generation == _generation;
                    _timer.Change(currentSample ? SampleIntervalMs : 0, Timeout.Infinite);
                    if (currentSample)
                    {
                        StatsUpdated?.Invoke(cpu, ram, gpu);
                    }
                }
                else
                {
                    ReleaseCounters();
                }
            }
        }
    }

    private double GetCpuUsage()
    {
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            return 0;
        }

        var idle = idleTime.Ticks;
        var total = kernelTime.Ticks + userTime.Ticks;
        var value = _previousTotal > 0 && total > _previousTotal && idle >= _previousIdle
            ? Math.Clamp(100.0 * (1.0 - (double)(idle - _previousIdle) / (total - _previousTotal)), 0, 100)
            : 0;
        _previousIdle = idle;
        _previousTotal = total;
        return value;
    }

    private static double GetRamUsage()
    {
        var status = new MemoryStatus { Length = MemoryStatusSize };
        return GlobalMemoryStatusEx(ref status) ? status.MemoryLoad : 0;
    }

    private double? GetGpuUsage()
    {
        var now = Environment.TickCount64;
        if (now >= _nextGpuRefresh)
        {
            _nextGpuRefresh = now + GpuCacheIntervalMs;
            RefreshGpuCounters();
        }

        double total = 0;
        var any = false;
        foreach (var counter in _gpuCounters.Values)
        {
            try
            {
                var value = counter.NextValue();
                if (float.IsFinite(value) && value >= 0)
                {
                    total += value;
                    any = true;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // The instance may have ended since the last enumeration.
            }
        }

        return any ? Math.Clamp(total, 0, 100) : null;
    }

    private void RefreshGpuCounters()
    {
        string[] instances;
        try
        {
            instances = _gpuCategory.GetInstanceNames();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            instances = [];
        }

        var active = instances.Where(name => name.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var name in _gpuCounters.Keys.Where(name => !active.Contains(name)).ToArray())
        {
            _gpuCounters.Remove(name, out var counter);
            counter?.Dispose();
        }

        foreach (var name in active)
        {
            if (_gpuCounters.ContainsKey(name))
            {
                continue;
            }

            PerformanceCounter? counter = null;
            try
            {
                counter = new PerformanceCounter(GpuCategory, GpuCounterName, name, readOnly: true);
                _ = counter.NextValue();
                _gpuCounters.Add(name, counter);
                counter = null;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
            {
                // Missing or inaccessible counters are retried after the next refresh.
            }
            finally
            {
                counter?.Dispose();
            }
        }
    }

    private void ReleaseCounters()
    {
        foreach (var counter in _gpuCounters.Values)
        {
            counter.Dispose();
        }

        _gpuCounters.Clear();
        _nextGpuRefresh = 0;
        _previousTotal = 0;
        _previousIdle = 0;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _enabled = false;
            _timer.Dispose();
            if (!_sampling)
            {
                ReleaseCounters();
            }
            StatsUpdated = null;
        }
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
        public readonly ulong Ticks => ((ulong)High << 32) | Low;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
