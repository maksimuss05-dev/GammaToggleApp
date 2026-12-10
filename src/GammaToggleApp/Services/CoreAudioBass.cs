using System.Runtime.InteropServices;

namespace GammaToggleApp.Services;

// DeviceTopology ABI from mmdeviceapi.h and devicetopology.h. Walk only the
// incoming render path of the connector belonging to the default endpoint.
internal static class CoreAudioBass
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEndpoints
    {
        void EnumAudioEndpoints(int flow, uint mask, out IntPtr collection);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice
    {
        void Activate(in Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        void OpenPropertyStore(uint mode, out IntPtr store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ITopology
    {
        void GetConnectorCount(out uint count);
        void GetConnector(uint index, out IConnector connector);
    }
    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IConnector
    {
        void GetConnectorType(out int type);
        void GetDataFlow(out int flow);
        void ConnectTo(IConnector connector);
        void Disconnect();
        void IsConnected(out int connected);
        void GetConnectedTo(out IConnector connector);
    }
    [ComImport, Guid("AE2DE0E4-5BCA-4F2D-AA46-5D13F8FDB3A9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPart
    {
        void GetName(out IntPtr name);
        void GetLocalId(out uint id);
        void GetGlobalId(out IntPtr id);
        void GetPartType(out int type);
        void GetSubType(out Guid type);
        void GetControlInterfaceCount(out uint count);
        void GetControlInterface(uint index, out IntPtr description);
        [PreserveSig] int EnumPartsIncoming(out IParts? parts);
        void EnumPartsOutgoing(out IParts parts);
        void GetTopologyObject(out ITopology topology);
        [PreserveSig] int Activate(uint context, in Guid iid, out IBass? bass);
    }
    [ComImport, Guid("6DAA848C-5EB0-45CC-AEA5-998A2CDA1FFB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IParts
    {
        void GetCount(out uint count);
        void GetPart(uint index, out IPart part);
    }
    [ComImport, Guid("A2B1A1D9-4DB3-425D-A2B2-BD335CB3E2E5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IBass
    {
        void GetChannelCount(out uint count);
        void GetLevelRange(uint channel, out float min, out float max, out float step);
        void GetLevel(uint channel, out float level);
        void SetLevel(uint channel, float level, IntPtr context);
        void SetLevelUniform(float level, IntPtr context);
        void SetLevelAllChannels([MarshalAs(UnmanagedType.LPArray, SizeParamIndex=1)] float[] levels, uint count, IntPtr context);
    }

    internal static IDevice Output(string? id = null)
    {
        var endpoints = (IEndpoints)new MMDeviceEnumerator();
        try
        {
            IDevice device;
            if (id == null) endpoints.GetDefaultAudioEndpoint(0, 1, out device);
            else endpoints.GetDevice(id, out device);
            return device;
        }
        finally { Marshal.ReleaseComObject(endpoints); }
    }

    internal static IBass? Find(IDevice device)
    {
        device.Activate(typeof(ITopology).GUID, 1, IntPtr.Zero, out var instance);
        var topology = (ITopology)instance;
        topology.GetConnectorCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            topology.GetConnector(i, out var endpoint);
            endpoint.IsConnected(out var connected);
            if (connected == 0) continue;
            endpoint.GetConnectedTo(out var adapter);
            var bass = FindUpstream((IPart)adapter, new HashSet<uint>());
            if (bass != null) return bass;
        }
        return null;
    }

    private static IBass? FindUpstream(IPart part, HashSet<uint> visited)
    {
        part.GetLocalId(out var id);
        if (!visited.Add(id)) return null;
        if (part.Activate(1, typeof(IBass).GUID, out var bass) >= 0 && bass != null) return bass;
        if (part.EnumPartsIncoming(out var parts) < 0 || parts == null) return null;
        parts.GetCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            parts.GetPart(i, out var next);
            if (FindUpstream(next, visited) is { } found) return found;
        }
        return null;
    }
}
