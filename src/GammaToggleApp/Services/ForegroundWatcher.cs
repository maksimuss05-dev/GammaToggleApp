using System.Runtime.InteropServices;

namespace GammaToggleApp.Services;

internal sealed class ForegroundWatcher : IDisposable
{
    private const uint EventSystemForeground = 3;
    private readonly WinEventProc _callback;
    private IntPtr _hook;

    internal ForegroundWatcher(Action changed)
    {
        _callback = (_, _, _, _, _, _, _) => changed();
        _hook = SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, _callback, 0, 0, 0);
    }

    internal bool IsActive => _hook != IntPtr.Zero;

    public void Dispose()
    {
        if (IsActive)
        {
            _ = UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private delegate void WinEventProc(IntPtr hook, uint type, IntPtr window, int idObject, int idChild, uint thread, uint time);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc callback,
        uint process, uint thread, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(IntPtr hook);
}
