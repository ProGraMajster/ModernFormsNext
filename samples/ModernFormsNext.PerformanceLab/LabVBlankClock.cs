using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ModernFormsNext.PerformanceLab;

// Owns the DXGI references on a dedicated worker. The UI requests one refresh
// at a time and receives its QPC timestamp through the existing dispatcher.
internal sealed unsafe class LabVBlankClock : IDisposable
{
    private const int DxgiNotFound = unchecked((int)0x887A0002);
    private static readonly Guid Factory1 = new("770aae78-f26f-4dba-a829-253c83d1b387");
    private readonly AutoResetEvent advance = new(false);
    private bool disposed;

    internal LabVBlankClock(nint monitor, Action<long> onRefresh, Action<Exception> onFailure)
    {
        if (monitor == 0)
            throw new InvalidOperationException("The benchmark window has no attached monitor.");

        var worker = new Thread(() => Run(monitor, onRefresh, onFailure)) {
            IsBackground = true,
            Name = "PerformanceLab DXGI output clock"
        };
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }

    internal void RequestNext()
    {
        lock (advance) {
            if (!disposed)
                advance.Set();
        }
    }

    public void Dispose()
    {
        lock (advance) {
            if (disposed)
                return;
            disposed = true;
            advance.Set();
        }
    }

    private void Run(nint monitor, Action<long> onRefresh, Action<Exception> onFailure)
    {
        nint output = 0;
        try {
            output = FindOutput(monitor);
            // IDXGIOutput::WaitForVBlank follows GetDesc through FindClosestMatchingMode.
            var waitForVBlank = (delegate* unmanaged[Stdcall]<nint, int>)(*(nint**)output)[10];
            while (advance.WaitOne()) {
                lock (advance) {
                    if (disposed)
                        return;
                }
                Check(waitForVBlank(output));
                long timestamp = Stopwatch.GetTimestamp();
                lock (advance) {
                    if (disposed)
                        return;
                }
                onRefresh(timestamp);
            }
        }
        catch (Exception error) {
            lock (advance) {
                if (disposed)
                    return;
            }
            onFailure(error);
        }
        finally {
            if (output != 0)
                Marshal.Release(output);
            lock (advance) {
                disposed = true;
                advance.Dispose();
            }
        }
    }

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
