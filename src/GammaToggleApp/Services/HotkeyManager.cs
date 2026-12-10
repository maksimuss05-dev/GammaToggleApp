using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using GammaToggleApp.Models;

namespace GammaToggleApp.Services;

public sealed class HotkeyManager : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyIdGamma = 0x1000;
    private const int HotkeyIdCornerBoost = 0x1001;
    private const int HotkeyIdCrosshair = 0x1002;
    public event EventHandler? CrosshairPressed;

    internal HotkeyRegisterResult RegisterCrosshair(Window window, HotkeyDefinition key) =>
        Register(window, (HotkeyIdCrosshair, key.Key == Key.None ? null : key));

    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private HwndSource? _source;
    private readonly Dictionary<int, HotkeyDefinition> _registered = new();
    private bool _disposed;

    internal HotkeyDefinition? RegisteredGamma => _registered.GetValueOrDefault(HotkeyIdGamma);

    public event EventHandler? GammaHotkeyPressed;
    public event EventHandler? CornerBoostHotkeyPressed;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public HotkeyRegisterResult RegisterGamma(Window window, HotkeyDefinition hotkey)
    {
        return Register(window, (HotkeyIdGamma, hotkey));
    }

    public HotkeyRegisterResult RegisterCornerBoost(Window window, HotkeyDefinition hotkey)
    {
        return Register(window, (HotkeyIdCornerBoost, hotkey.Key == Key.None ? null : hotkey));
    }

    internal HotkeyRegisterResult RegisterHotkeys(Window window, HotkeyDefinition gamma, HotkeyDefinition? cornerBoost)
    {
        if (cornerBoost?.Key == Key.None)
        {
            cornerBoost = null;
        }
        if (gamma == cornerBoost)
        {
            return HotkeyRegisterResult.Fail("Назначьте разные хоткеи для гаммы и Dark Corner Boost.");
        }
        return Register(window, (HotkeyIdGamma, gamma), (HotkeyIdCornerBoost, cornerBoost));
    }

    public void UnregisterGamma()
    {
        Unregister(HotkeyIdGamma);
    }

    public void UnregisterCornerBoost()
    {
        Unregister(HotkeyIdCornerBoost);
    }

    public void UnregisterAll()
    {
        Unregister(HotkeyIdCrosshair);
        UnregisterGamma();
        UnregisterCornerBoost();
    }

    private HotkeyRegisterResult Register(Window window, params (int Id, HotkeyDefinition? Hotkey)[] requested)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || HwndSource.FromHwnd(handle) is not { IsDisposed: false } source)
        {
            return HotkeyRegisterResult.Fail("Окно приложения ещё не готово для регистрации хоткея.");
        }

        if (!ReferenceEquals(source, _source))
        {
            UnregisterAll();
            if (_source is { IsDisposed: false } previous)
            {
                previous.RemoveHook(WndProc);
            }
            _source = source;
            _source.AddHook(WndProc);
        }

        var changes = requested.Select(item => (item.Id, item.Hotkey, Previous: _registered.GetValueOrDefault(item.Id)))
            .Where(item => item.Hotkey != item.Previous)
            .ToArray();

        var retained = _registered.Where(pair => requested.All(r => r.Id != pair.Key)).Select(pair => pair.Value);
        var combinations = retained.Concat(requested.Where(r => r.Hotkey != null).Select(r => r.Hotkey!)).ToArray();
        if (combinations.Distinct().Count() != combinations.Length)
            return HotkeyRegisterResult.Fail("Назначьте разные сочетания для гаммы, прицела и Dark Corner Boost.");

        // Free changed IDs before registering either new key, including when their combinations are swapped.
        foreach (var change in changes)
        {
            Unregister(change.Id);
        }

        foreach (var change in changes)
        {
            if (change.Hotkey is not { } hotkey)
            {
                continue;
            }

            var errorCode = TryRegister(handle, change.Id, hotkey);
            if (errorCode is null)
            {
                continue;
            }

            foreach (var item in changes)
            {
                Unregister(item.Id);
            }

            var restored = true;
            foreach (var item in changes)
            {
                if (item.Previous is { } oldHotkey && TryRegister(handle, item.Id, oldHotkey) is not null)
                {
                    restored = false;
                }
            }

            var message = errorCode == ErrorHotkeyAlreadyRegistered
                ? $"Сочетание {hotkey} уже занято (Windows 1409). Выберите другую комбинацию."
                : $"Не удалось зарегистрировать {hotkey} (код Windows: {errorCode}).";
            if (!restored)
            {
                message += " Не все прежние хоткеи удалось восстановить.";
            }
            return HotkeyRegisterResult.Fail(message);
        }

        return HotkeyRegisterResult.Ok();
    }

    private int? TryRegister(IntPtr handle, int id, HotkeyDefinition hotkey)
    {
        var vk = (uint)KeyInterop.VirtualKeyFromKey(hotkey.Key);
        if (!RegisterHotKey(handle, id, (uint)hotkey.Modifiers | 0x4000, vk))
        {
            return Marshal.GetLastWin32Error();
        }

        _registered[id] = hotkey;
        return null;
    }

    private void Unregister(int hotkeyId)
    {
        if (_source is { IsDisposed: false } source)
        {
            _ = UnregisterHotKey(source.Handle, hotkeyId);
        }
        _registered.Remove(hotkeyId);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        UnregisterAll();
        if (_source is { IsDisposed: false } source)
        {
            source.RemoveHook(WndProc);
        }
        _source = null;
        _disposed = true;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _registered.TryGetValue(wParam.ToInt32(), out var hotkey) &&
            ((long)lParam & 0xffff) == (long)hotkey.Modifiers &&
            ((long)lParam >> 16 & 0xffff) == KeyInterop.VirtualKeyFromKey(hotkey.Key))
        {
            var id = wParam.ToInt32();
            if (id == HotkeyIdGamma)
            {
                GammaHotkeyPressed?.Invoke(this, EventArgs.Empty);
                handled = true;
            }
            else if (id == HotkeyIdCrosshair)
            {
                CrosshairPressed?.Invoke(this, EventArgs.Empty);
                handled = true;
            }
            else if (id == HotkeyIdCornerBoost)
            {
                CornerBoostHotkeyPressed?.Invoke(this, EventArgs.Empty);
                handled = true;
            }
        }

        return IntPtr.Zero;
    }
}
