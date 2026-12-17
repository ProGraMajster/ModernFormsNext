using System;
using System.Runtime.InteropServices;

namespace ModernFormsNext.WindowKit.Backend.Windows;

// Own and enumerate DXGI outputs exclusively on the animation clock worker.
internal sealed unsafe class DxgiAnimationFrameWait : IWindowsAnimationFrameWait
{
    private const int DxgiNotFound = unchecked((int)0x887A0002);
    private static readonly Guid Factory1 = new("770aae78-f26f-4dba-a829-253c83d1b387");
    private readonly nint output;

    internal DxgiAnimationFrameWait(nint monitor) => output = FindOutput(monitor);

    public bool WaitForFrame()
    {
        // IDXGIOutput::WaitForVBlank follows GetDesc through FindClosestMatchingMode.
        var wait = (delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)output)[10];
        Check(wait(output));
        return true;
    }

    public void Dispose() => Marshal.Release(output);

    private static nint FindOutput(nint monitor)
    {
        Check(CreateDXGIFactory1(Factory1, out nint factory));
        try {
            var enumAdapters1 = (delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)(*(nint**)factory)[12];
            for (uint adapterIndex = 0; ; adapterIndex++) {
                nint adapter;
                int adapterStatus = enumAdapters1(factory, adapterIndex, &adapter);
                if (adapterStatus == DxgiNotFound)
                    break;
                Check(adapterStatus);
                try {
                    var enumOutputs = (delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)(*(nint**)adapter)[7];
                    for (uint outputIndex = 0; ; outputIndex++) {
                        nint output;
                        int outputStatus = enumOutputs(adapter, outputIndex, &output);
                        if (outputStatus == DxgiNotFound)
                            break;
                        Check(outputStatus);
                        bool selected = false;
                        try {
                            var getDesc = (delegate* unmanaged[Stdcall]<nint, OutputDescription*, int>)(*(nint**)output)[7];
                            OutputDescription description;
                            Check(getDesc(output, &description));
                            if (description.AttachedToDesktop != 0 && description.Monitor == monitor) {
                                selected = true;
                                return output;
                            }
                        }
                        finally {
                            if (!selected)
                                Marshal.Release(output);
                        }
                    }
                }
                finally {
                    Marshal.Release(adapter);
                }
            }
        }
        finally {
            Marshal.Release(factory);
        }

        throw new InvalidOperationException("DXGI could not identify the output hosting the benchmark window.");
    }

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [StructLayout(LayoutKind.Sequential)]
    private struct OutputDescription
    {
        internal fixed char DeviceName[32];
        internal int Left, Top, Right, Bottom;
        internal int AttachedToDesktop, Rotation;
        internal nint Monitor;
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(in Guid riid, out nint factory);
}
