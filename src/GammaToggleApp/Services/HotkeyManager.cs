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
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private HwndSource? _source;
    private bool _disposed;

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
        return Register(window, hotkey, HotkeyIdGamma, h => GammaHotkeyPressed?.Invoke(this, h));
    }

    public HotkeyRegisterResult RegisterCornerBoost(Window window, HotkeyDefinition hotkey)
    {
        return Register(window, hotkey, HotkeyIdCornerBoost, h => CornerBoostHotkeyPressed?.Invoke(this, h));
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
        UnregisterGamma();
        UnregisterCornerBoost();
    }

    private HotkeyRegisterResult Register(Window window, HotkeyDefinition hotkey, int hotkeyId, Action<EventArgs> onPressed)
    {
        var helper = new WindowInteropHelper(window);
        _source = HwndSource.FromHwnd(helper.Handle);
        if (_source is null)
        {
            return HotkeyRegisterResult.Fail("Окно приложения ещё не готово для регистрации хоткея.");
        }

        _source.AddHook(WndProc);
        var vk = (uint)KeyInterop.VirtualKeyFromKey(hotkey.Key);
        var modifiers = (uint)hotkey.Modifiers;

        if (RegisterHotKey(helper.Handle, hotkeyId, modifiers, vk))
        {
            return HotkeyRegisterResult.Ok();
        }

        var errorCode = Marshal.GetLastWin32Error();
        var message = errorCode switch
        {
            ErrorHotkeyAlreadyRegistered =>
                $"Сочетание {hotkey} уже занято другой программой. Выберите другую клавишу или модификаторы.",
            _ => $"Не удалось зарегистрировать {hotkey} (код Windows: {errorCode})."
        };

        return HotkeyRegisterResult.Fail(message);
    }

    private void Unregister(int hotkeyId)
    {
        if (_source is null)
        {
            return;
        }

        _ = UnregisterHotKey(_source.Handle, hotkeyId);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        UnregisterAll();
        _source?.RemoveHook(WndProc);
        _source = null;
        _disposed = true;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            var id = wParam.ToInt32();
            if (id == HotkeyIdGamma)
            {
                GammaHotkeyPressed?.Invoke(this, EventArgs.Empty);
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

public sealed class HotkeyRegisterResult
{
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }

    public static HotkeyRegisterResult Ok() => new() { Success = true };
    public static HotkeyRegisterResult Fail(string error) => new() { Success = false, ErrorMessage = error };
}