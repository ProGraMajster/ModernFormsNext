using System.Runtime.InteropServices;
using SkiaSharp;

namespace ModernFormsNext.GpuQualification;

/// <summary>Owns a Ganesh context and wrappers for the current window framebuffer on its owner thread.</summary>
internal sealed class GlTarget : IDisposable
{
    private readonly GRGlInterface api;
    private readonly GRContext context;
    private readonly ReadInteger readInteger;
    private GRBackendRenderTarget? target;
    private SKSurface? surface;
    private readonly int stencilBits, sampleCount;
    private bool disposed;

    internal GlTarget(Func<string, nint> resolve, bool gles)
    {
        var readString = Load<ReadString>(resolve, "glGetString");
        readInteger = Load<ReadInteger>(resolve, "glGetIntegerv");
        string GetString(uint key) => Marshal.PtrToStringAnsi(readString(key)) ?? "";
        Vendor = GetString(0x1F00);
        Renderer = GetString(0x1F01);
        Version = GetString(0x1F02);
        if (Vendor.Length == 0 || Renderer.Length == 0 ||
            new[] { "gdi generic", "llvmpipe", "software rasterizer", "swiftshader", "basic render driver", "warp" }
                .Any(text => Renderer.Contains(text, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"The current GL implementation is not a hardware candidate: {Renderer}");
        readInteger(0x0D57, out stencilBits);
        readInteger(0x80A9, out sampleCount);
        api = (gles ? GRGlInterface.CreateGles(name => resolve(name)) : GRGlInterface.CreateOpenGl(name => resolve(name)))
            ?? throw new InvalidOperationException("Skia could not bind the current GL context.");
        try
        {
            context = GRContext.CreateGl(api) ?? throw new InvalidOperationException("Ganesh GL context creation failed.");
        }
        catch
        {
            api.Dispose();
            throw;
        }
    }

    internal string Vendor { get; }
    internal string Renderer { get; }
    internal string Version { get; }
    internal SKSurface Surface => surface ?? throw new InvalidOperationException("Framebuffer is unavailable.");

    internal void Resize(int width, int height)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        context.Flush();
        context.Submit(true);
        surface?.Dispose();
        surface = null;
        target?.Dispose();
        target = new GRBackendRenderTarget(width, height, sampleCount, stencilBits, new GRGlFramebufferInfo(0, 0x8058));
        surface = SKSurface.Create(context, target, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888)
            ?? throw new InvalidOperationException("Skia could not wrap the native RGBA8 framebuffer.");
    }

    internal void Submit()
    {
        context.Flush(Surface);
        context.Submit(false);
    }

    internal void Finish()
    {
        context.Flush();
        context.Submit(true);
    }

    internal long CacheBytes
    {
        get { context.GetResourceCacheUsage(out _, out long bytes); return bytes; }
    }

    internal void Abandon()
    {
        // The platform reported lost/invalid native backing. Release Skia wrappers
        // without issuing resource deletion calls to the lost context.
        context.AbandonContext(false);
        Dispose();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        surface?.Dispose();
        target?.Dispose();
        context.Dispose();
        api.Dispose();
    }

    internal static T Load<T>(Func<string, nint> resolve, string name) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(resolve(name));

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint ReadString(uint name);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void ReadInteger(uint name, out int value);
}
