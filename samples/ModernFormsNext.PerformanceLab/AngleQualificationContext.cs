using System.Runtime.InteropServices;
using ModernFormsNext.GpuQualification;

namespace ModernFormsNext.PerformanceLab;

/// <summary>Uses a desktop ANGLE build for the optional D3D11 hardware qualification mode.</summary>
internal sealed class AngleQualificationContext : IQualificationGlContext
{
    private nint module;
    private readonly EglWindowContext native;

    internal AngleQualificationContext(nint window)
    {
        string directory = Environment.GetEnvironmentVariable("MFN_GPU_PROBE_ANGLE_DIRECTORY")
            ?? throw new InvalidOperationException("Set MFN_GPU_PROBE_ANGLE_DIRECTORY to the desktop av_libglesv2.dll directory.");
        try
        {
            module = NativeLibrary.Load(System.IO.Path.GetFullPath(System.IO.Path.Combine(directory, "av_libglesv2.dll")));
            var get = Marshal.GetDelegateForFunctionPointer<GetProcAddress>(NativeLibrary.GetExport(module, "EGL_GetProcAddress"));
            native = new(name => get(name), name => get(name), window, angle: true);
        }
        catch
        {
            ReleaseModule();
            throw;
        }
    }

    public bool UsesGles => true;
    public nint Resolve(string name) => native.Resolve(name);
    public bool SetSwapInterval(int interval) => native.SetSwapInterval(interval);
    public void Present() => native.Present();

    public void Dispose()
    {
        if (module == 0) return;
        native.Dispose();
        ReleaseModule();
    }

    private void ReleaseModule()
    {
        if (module != 0) NativeLibrary.Free(module);
        module = 0;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint GetProcAddress([MarshalAs(UnmanagedType.LPStr)] string name);
}
