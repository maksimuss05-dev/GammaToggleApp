using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Timer = System.Threading.Timer;

namespace GammaToggleApp.Services;

public sealed class SystemMonitorService : IDisposable
{
    private readonly Timer _timer;
    private readonly object _lock = new();
    private bool _isPaused = false;
    private bool _disposed = false;

    // For CPU calculation via GetSystemTimes
    private ulong _prevIdleTime = 0;
    private ulong _prevTotalTime = 0;
    private bool _firstCpuSample = true;

    // GPU PerformanceCounter caching
    private PerformanceCounter[]? _gpuCounters = null;
    private DateTime _gpuCountersCachedAt = DateTime.MinValue;
    private const int GpuCounterCacheSeconds = 30;

    public event Action<double, double, double?>? StatsUpdated;

    public SystemMonitorService()
    {
        _timer = new Timer(OnTimerElapsed, null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _isPaused = false;
            _timer.Change(TimeSpan.Zero, TimeSpan.FromMilliseconds(1500));
        }
    }

    public void Pause()
    {
        lock (_lock)
        {
            _isPaused = true;
        }
    }

    public void Resume()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _isPaused = false;
        }
    }

    private void OnTimerElapsed(object? state)
    {
        bool paused;
        lock (_lock)
        {
            paused = _isPaused || _disposed;
        }

        if (paused) return;

        try
        {
            double cpu = GetCpuUsage();
            double ram = GetRamUsage();
            double? gpu = GetGpuUsage();

            StatsUpdated?.Invoke(cpu, ram, gpu);
        }
        catch
        {
            // Silent fail - monitoring should never crash the app
            StatsUpdated?.Invoke(0, 0, null);
        }
    }

    // CPU via GetSystemTimes (instant, no warmup, no locale issues)
    private double GetCpuUsage()
    {
        if (!GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime))
        {
            return 0;
        }

        ulong idle = ((ulong)idleTime.dwHighDateTime << 32) | (ulong)idleTime.dwLowDateTime;
        ulong kernel = ((ulong)kernelTime.dwHighDateTime << 32) | (ulong)kernelTime.dwLowDateTime;
        ulong user = ((ulong)userTime.dwHighDateTime << 32) | (ulong)userTime.dwLowDateTime;

        ulong total = kernel + user;

        if (_firstCpuSample)
        {
            _prevIdleTime = idle;
            _prevTotalTime = total;
            _firstCpuSample = false;
            return 0;
        }

        ulong idleDiff = idle - _prevIdleTime;
        ulong totalDiff = total - _prevTotalTime;

        _prevIdleTime = idle;
        _prevTotalTime = total;

        if (totalDiff == 0) return 0;

        double cpuPercent = 100.0 * (1.0 - (double)idleDiff / totalDiff);
        return Math.Clamp(cpuPercent, 0, 100);
    }

    // RAM via GlobalMemoryStatusEx
    private double GetRamUsage()
    {
        var memStatus = new MEMORYSTATUSEX();
        memStatus.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));

        if (!GlobalMemoryStatusEx(ref memStatus))
        {
            return 0;
        }

        if (memStatus.ullTotalPhys == 0) return 0;

        double usedPercent = 100.0 * (double)(memStatus.ullTotalPhys - memStatus.ullAvailPhys) / memStatus.ullTotalPhys;
        return Math.Clamp(usedPercent, 0, 100);
    }

    // GPU via PerformanceCounter (GPU Engine -> Utilization Percentage for engtype_3D)
    private double? GetGpuUsage()
    {
        try
        {
            var counters = GetOrCreateGpuCounters();
            if (counters == null || counters.Length == 0)
            {
                return null;
            }

            double totalUtilization = 0;
            int validCount = 0;

            foreach (var counter in counters)
            {
                try
                {
                    float val = counter.NextValue();
                    if (val >= 0)
                    {
                        totalUtilization += val;
                        validCount++;
                    }
                }
                catch
                {
                    // Ignore individual counter failures
                }
            }

            if (validCount == 0) return null;

            // Sum of all 3D engine utilizations (can exceed 100% on multi-GPU, clamp)
            return Math.Clamp(totalUtilization, 0, 100);
        }
        catch
        {
            return null;
        }
    }

    private PerformanceCounter[]? GetOrCreateGpuCounters()
    {
        lock (_lock)
        {
            if (_gpuCounters != null && (DateTime.Now - _gpuCountersCachedAt).TotalSeconds < GpuCounterCacheSeconds)
            {
                return _gpuCounters;
            }

            try
            {
                if (!PerformanceCounterCategory.Exists("GPU Engine"))
                {
                    _gpuCounters = Array.Empty<PerformanceCounter>();
                    _gpuCountersCachedAt = DateTime.Now;
                    return _gpuCounters;
                }

                var category = new PerformanceCounterCategory("GPU Engine");
                var instanceNames = category.GetInstanceNames();
                var list = new List<PerformanceCounter>();

                foreach (string instanceName in instanceNames)
                {
                    // Filter for 3D engine instances (engtype_3D)
                    if (instanceName.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            var counter = new PerformanceCounter("GPU Engine", "Utilization Percentage", instanceName, true);
                            // Prime the counter (first call returns 0)
                            counter.NextValue();
                            list.Add(counter);
                        }
                        catch
                        {
                            // Ignore individual counter creation failures
                        }
                    }
                }

                _gpuCounters = list.Count > 0 ? list.ToArray() : Array.Empty<PerformanceCounter>();
                _gpuCountersCachedAt = DateTime.Now;
                return _gpuCounters;
            }
            catch
            {
                _gpuCounters = Array.Empty<PerformanceCounter>();
                _gpuCountersCachedAt = DateTime.Now;
                return _gpuCounters;
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _isPaused = true;
        }

        _timer.Dispose();

        if (_gpuCounters != null)
        {
            foreach (var c in _gpuCounters)
            {
                try { c.Dispose(); } catch { }
            }
            _gpuCounters = null;
        }
    }

    // Win32 API
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }
}