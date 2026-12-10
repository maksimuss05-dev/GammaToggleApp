using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GammaToggleApp.Services;

// Microsoft Bass Boost APO parameters. Only use an instance that advertises both
// parameters, and keep its user overrides (including absent values) for restoration.
internal sealed class WindowsBassEffect
{
    private static readonly PropertyKey EnableKey = new(new("1864a4e0-efc1-45e6-a675-5786cbf3b9f0"), 4);
    private static readonly PropertyKey GainKey = new(new("ae7f0b2a-96fc-493a-9247-a019f1f701e1"), 3);
    private readonly IStore _user;
    private readonly Variant _originalGain;
    private readonly Variant _originalEnable;

    private WindowsBassEffect(IStore user, Variant gain, Variant enable)
    {
        _user = user;
        _originalGain = gain;
        _originalEnable = enable;
    }

    internal static WindowsBassEffect? Find(CoreAudioBass.IDevice device, string endpoint)
    {
        var last = endpoint.LastIndexOf('{');
        if (last < 0 || !Guid.TryParse(endpoint[last..], out var endpointId)) return null;
        using var fx = Registry.LocalMachine.OpenSubKey(
            $@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\{endpointId:B}\FxProperties");
        if (fx == null || fx.GetValue("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5") is int disabled && disabled != 0)
            return null;

        foreach (var name in fx.GetSubKeyNames())
        {
            if (!Guid.TryParse(name, out var context)) continue;
            var pointer = Marshal.AllocCoTaskMem(Marshal.SizeOf<Guid>());
            var parameter = Marshal.AllocCoTaskMem(Marshal.SizeOf<Variant>());
            try
            {
                Marshal.StructureToPtr(context, pointer, false);
                Marshal.StructureToPtr(new Variant { Type = 72, Pointer = pointer }, parameter, false);
                device.Activate(typeof(IEffects).GUID, 1, parameter, out var instance);
                var effects = (IEffects)instance;
                effects.OpenDefaultPropertyStore(0, out var defaults);
                effects.OpenUserPropertyStore(2, out var user);
                if (TryRead(user, defaults, GainKey, out var gain) &&
                    TryRead(user, defaults, EnableKey, out var enable))
                    return new WindowsBassEffect(user, gain, enable);
            }
            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidCastException)
            { /* This effect instance does not expose a writable Microsoft bass control. */ }
            finally
            {
                Marshal.FreeCoTaskMem(parameter);
                Marshal.FreeCoTaskMem(pointer);
            }
        }
        return null;
    }

    private static bool TryRead(IStore user, IStore defaults, PropertyKey key, out Variant original)
    {
        user.GetValue(key, out original);
        if (original.Type == 3) return true;
        if (original.Type != 0)
        {
            PropVariantClear(ref original);
            return false;
        }
        defaults.GetValue(key, out var value);
        try { return value.Type == 3; }
        finally { PropVariantClear(ref value); }
    }

    internal int Apply(int requested)
    {
        // The Microsoft enhancement uses 3 dB increments. Stay below the requested gain.
        int db = Math.Clamp(requested / 3, 1, 8) * 3;
        _user.SetValue(GainKey, new Variant { Type = 3, Number = db / 3 - 1 });
        _user.SetValue(EnableKey, new Variant { Type = 3, Number = 2 });
        _user.Commit();
        return db;
    }

    internal void Restore()
    {
        _user.SetValue(EnableKey, _originalEnable);
        _user.SetValue(GainKey, _originalGain);
        _user.Commit();
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct PropertyKey(Guid format, uint id)
    {
        public readonly Guid Format = format;
        public readonly uint Id = id;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct Variant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public int Number;
        [FieldOffset(8)] public IntPtr Pointer;
    }

    [ComImport, Guid("302AE7F9-D7E0-43E4-971B-1F8293613D2A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEffects
    {
        void OpenDefaultPropertyStore(uint access, out IStore store);
        void OpenUserPropertyStore(uint access, out IStore store);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(in PropertyKey key, out Variant variant);
        void SetValue(in PropertyKey key, in Variant variant);
        void Commit();
    }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref Variant variant);
}
