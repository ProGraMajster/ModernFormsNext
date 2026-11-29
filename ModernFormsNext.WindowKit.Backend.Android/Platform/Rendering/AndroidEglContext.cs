using System.Runtime.InteropServices;
using Android.Views;
using Java.Interop;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using static ModernFormsNext.WindowKit.Backend.Android.Rendering.AndroidEglNative;
using NativeSurface = Android.Views.Surface;

namespace ModernFormsNext.WindowKit.Backend.Android.Rendering;

// Keeps Ganesh and its resource cache across window-surface recreation. A private
// pbuffer permits releasing old framebuffer wrappers with the same context current.
internal sealed class AndroidEglContext : IDisposable
{
    private static readonly int[] ConfigAttributes = [
        0x3024, 8, 0x3023, 8, 0x3022, 8, 0x3021, 8, 0x3026, 8, // RGBA8 and eight stencil bits.
        0x3033, 0x0005, 0x3040, 0x0040, None // Window and pbuffer, OpenGL ES 3.
    ];
    private static readonly int[] ContextAttributes = [0x3098, 3, None];
    private static readonly int[] PbufferAttributes = [Width, 1, Height, 1, None];
    private static readonly int[] WindowAttributes = [None];

    private nint display, config, context, pbuffer, surface, window;
    private bool initialized, contextLost;
    private NativeSurface? javaSurface;
    private GRGlInterface? gl;
    private GRContext? ganesh;
    private GRBackendRenderTarget? framebuffer;
    private SKSurface? backing;
    private SKImageInfo info;
    private string? vendor, renderer, version;
    private double scale;
    private long generation;

    internal AndroidEglContext()
    {
        var prior = Binding.Capture();
        try
        {
            display = eglGetDisplay(0);
            Check(display != 0, "eglGetDisplay", GpuTargetFailure.HardwareUnavailable);
            Check(eglInitialize(display, out _, out _) != 0, "eglInitialize", GpuTargetFailure.HardwareUnavailable);
            initialized = true;
            Check(eglBindAPI(OpenGlesApi) != 0, "eglBindAPI", GpuTargetFailure.HardwareUnavailable);
            Check(eglChooseConfig(display, ConfigAttributes, out config, 1, out int matches) != 0,
                "eglChooseConfig", GpuTargetFailure.InitializationFailed);
            if (matches == 0)
                throw new GpuTargetException(GpuTargetFailure.HardwareUnavailable,
                    "No EGL configuration provides an RGBA8 OpenGL ES 3 window surface with stencil.");
            context = eglCreateContext(display, config, 0, ContextAttributes);
            Check(context != 0, "eglCreateContext", GpuTargetFailure.InitializationFailed);
            pbuffer = eglCreatePbufferSurface(display, config, PbufferAttributes);
            Check(pbuffer != 0, "eglCreatePbufferSurface", GpuTargetFailure.InitializationFailed);
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            if (prior.Api != OpenGlesApi) eglBindAPI(prior.Api);
        }
    }

    internal void Attach(global::Android.Graphics.SurfaceTexture texture)
    {
        javaSurface = new NativeSurface(texture);
        window = ANativeWindow_fromSurface(JniEnvironment.EnvironmentPointer, javaSurface.Handle);
        if (window == 0)
            throw new GpuTargetException(GpuTargetFailure.SurfaceLost, "Android did not supply a native window for the texture.");
        surface = eglCreateWindowSurface(display, config, window, WindowAttributes);
        Check(surface != 0, "eglCreateWindowSurface", GpuTargetFailure.InitializationFailed);
    }

    internal Binding Bind()
    {
        var prior = Binding.Capture();
        try
        {
            Check(eglBindAPI(OpenGlesApi) != 0, "eglBindAPI", GpuTargetFailure.InitializationFailed);
            Check(eglMakeCurrent(display, surface, surface, context) != 0, "eglMakeCurrent", GpuTargetFailure.InitializationFailed);
            return prior;
        }
        catch
        {
            Restore(prior);
            throw;
        }
    }

    internal void Restore(Binding prior) => prior.Restore(display);

    internal GpuTargetFrame? GetFrame(double density)
    {
        Check(eglQuerySurface(display, surface, Width, out int width) != 0, "eglQuerySurface(width)", GpuTargetFailure.SurfaceLost);
        Check(eglQuerySurface(display, surface, Height, out int height) != 0, "eglQuerySurface(height)", GpuTargetFailure.SurfaceLost);
        if (width <= 0 || height <= 0) return null;
        EnsureGanesh();
        if (ganesh!.IsAbandoned) throw Lost("Skia reported an abandoned OpenGL ES context.");
        if (backing is null || info.Width != width || info.Height != height || scale != density)
        {
            ReleaseBacking();
            glGetIntegerv(0x0D57, out int stencilBits); // GL_STENCIL_BITS
            glGetIntegerv(0x80A9, out int samples); // GL_SAMPLES
            framebuffer = new(width, height, samples, stencilBits, new GRGlFramebufferInfo(0, 0x8058)); // GL_RGBA8
            backing = SKSurface.Create(ganesh, framebuffer, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888)
                ?? throw new GpuTargetException(GpuTargetFailure.InitializationFailed, "Skia could not wrap the OpenGL ES framebuffer.");
            info = new(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            scale = density;
            generation++;
        }
        return new(backing.Canvas, info, generation, renderer, vendor, version);
    }

    internal TimeSpan? Present(bool measure)
    {
        if (ganesh!.IsAbandoned) throw Lost("Skia reported an abandoned OpenGL ES context.");
        ganesh.Flush(backing!);
        ganesh.Submit(false);
        long started = measure ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        Check(eglSwapBuffers(display, surface) != 0, "eglSwapBuffers", GpuTargetFailure.PresentationFailed);
        return measure ? System.Diagnostics.Stopwatch.GetElapsedTime(started) : null;
    }

    internal void ReleaseWindow()
    {
        if (surface != 0 && backing is not null)
        {
            var prior = Binding.Capture();
            try
            {
                Check(eglBindAPI(OpenGlesApi) != 0 && eglMakeCurrent(display, pbuffer, pbuffer, context) != 0,
                    "eglMakeCurrent(cleanup)", GpuTargetFailure.ContextLost);
                ReleaseBacking();
            }
            catch (GpuTargetException)
            {
                contextLost = true;
                throw;
            }
            finally { Restore(prior); }
        }
        DestroyWindow();
    }

    private void EnsureGanesh()
    {
        if (ganesh is not null) return;
        renderer = Marshal.PtrToStringAnsi(glGetString(0x1F01));
        vendor = Marshal.PtrToStringAnsi(glGetString(0x1F00));
        version = Marshal.PtrToStringAnsi(glGetString(0x1F02));
        if (string.IsNullOrWhiteSpace(renderer) || string.IsNullOrWhiteSpace(vendor) ||
            renderer.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("softpipe", StringComparison.OrdinalIgnoreCase) ||
            renderer.Contains("software rasterizer", StringComparison.OrdinalIgnoreCase))
            throw new GpuTargetException(GpuTargetFailure.HardwareUnavailable,
                $"EGL did not supply a supported hardware OpenGL ES implementation: {renderer ?? "(unknown)"}.");
        gl = GRGlInterface.CreateGles(name => eglGetProcAddress(name));
        ganesh = gl is null ? null : GRContext.CreateGl(gl);
        if (ganesh is null)
            throw new GpuTargetException(GpuTargetFailure.InitializationFailed, "Skia could not initialize OpenGL ES Ganesh.");
    }

    private GpuTargetException Lost(string message)
    {
        contextLost = true;
        return new(GpuTargetFailure.ContextLost, message);
    }

    private void Check(bool success, string operation, GpuTargetFailure failure)
    {
        if (success) return;
        int error = eglGetError();
        string message = $"{operation} failed with EGL error 0x{error:X4}.";
        if (error == ContextLost || failure == GpuTargetFailure.ContextLost) throw Lost(message);
        if (error is BadSurface or BadCurrentSurface or BadNativeWindow) failure = GpuTargetFailure.SurfaceLost;
        throw new GpuTargetException(failure, message);
    }

    private void ReleaseBacking()
    {
        backing?.Dispose();
        framebuffer?.Dispose();
        backing = null;
        framebuffer = null;
    }

    private void DestroyWindow()
    {
        if (surface != 0) eglDestroySurface(display, surface);
        if (window != 0) ANativeWindow_release(window);
        javaSurface?.Release();
        javaSurface?.Dispose();
        javaSurface = null;
        surface = window = 0;
    }

    public void Dispose()
    {
        if (display == 0) return;
        var prior = Binding.Capture();
        try
        {
            if (ganesh is not null && (contextLost || eglBindAPI(OpenGlesApi) == 0 ||
                eglMakeCurrent(display, pbuffer, pbuffer, context) == 0))
                ganesh.AbandonContext(false);
            ReleaseBacking();
            ganesh?.Dispose();
            gl?.Dispose();
        }
        finally
        {
            if (initialized)
            {
                prior.Restore(display, context);
                DestroyWindow();
                if (pbuffer != 0) eglDestroySurface(display, pbuffer);
                if (context != 0) eglDestroyContext(display, context);
                eglTerminate(display);
            }
            display = 0;
        }
    }
}
