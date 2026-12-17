using System.Runtime.InteropServices;

namespace ModernFormsNext.WindowKit.Backend.Windows.Win32;

// This device belongs to EGL. QueryInterface and GetAdapter return separate references
// that must be released. The EGL device itself is valid while its display is initialized.
internal readonly record struct AngleD3D11Adapter(string Name, uint VendorId, uint DeviceId, int FeatureLevel, ulong Luid)
{
    private static readonly Guid DxgiDevice = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
    private static readonly Guid DxgiAdapter1 = new("29038f61-3839-4626-91fd-086879011a05");

    internal static unsafe AngleD3D11Adapter Read(nint device)
    {
        nint dxgi = 0, adapter = 0, adapter1 = 0;
        try {
            Check(Marshal.QueryInterface(device, DxgiDevice, out dxgi));
            // IDXGIDevice::GetAdapter follows IDXGIObject's four methods.
            var getAdapter = (delegate* unmanaged[Stdcall]<nint, nint*, int>)(*(nint**)dxgi)[7];
            Check(getAdapter(dxgi, &adapter));
            Check(Marshal.QueryInterface(adapter, DxgiAdapter1, out adapter1));
            // IDXGIAdapter1::GetDesc1 follows IDXGIAdapter's three methods.
            var getDesc1 = (delegate* unmanaged[Stdcall]<nint, AdapterDescription*, int>)(*(nint**)adapter1)[10];
            AdapterDescription description;
            Check(getDesc1(adapter1, &description));
            if ((description.Flags & 2) != 0)
                throw AngleModule.Unavailable("ANGLE selected a software DXGI adapter.");
            var getFeatureLevel = (delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)device)[37];
            ulong luid = ((ulong)(uint)description.AdapterLuidHigh << 32) | description.AdapterLuidLow;
            return new(new string(description.Name), description.VendorId, description.DeviceId, getFeatureLevel(device), luid);
        }
        finally {
            if (adapter1 != 0) Marshal.Release(adapter1);
            if (adapter != 0) Marshal.Release(adapter);
            if (dxgi != 0) Marshal.Release(dxgi);
        }
    }

    private static void Check(int result)
    {
        if (result < 0) throw AngleModule.Unavailable($"Could not verify the ANGLE D3D11 adapter (HRESULT 0x{result:X8}).");
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct AdapterDescription
    {
        internal fixed char Name[128];
        internal uint VendorId, DeviceId, SubSystemId, Revision;
        internal nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        internal uint AdapterLuidLow;
        internal int AdapterLuidHigh;
        internal uint Flags;
    }
}
