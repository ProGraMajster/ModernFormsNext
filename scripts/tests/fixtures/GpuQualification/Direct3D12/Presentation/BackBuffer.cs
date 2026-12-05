using SkiaSharp;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace ModernFormsNext.GpuQualification;

internal sealed class BackBuffer : IDisposable
{
    private readonly ID3D12Resource resource;
    private bool disposed;

    internal BackBuffer(GRContext context, IDXGISwapChain3 swapchain, int index, int width, int height)
    {
        resource = swapchain.GetBuffer<ID3D12Resource>(index);
        try {
            var description = resource.Description;
            if (description.Width != (ulong)width || description.Height != height || description.Format != Format.R8G8B8A8_UNorm)
                throw new InvalidOperationException("DXGI buffer description differs from the approved client extent or format.");
            // DXGI lends the idle back buffer in PRESENT. Ganesh performs its own transitions during drawing.
            using var info = new GRD3DTextureResourceInfo {
                Resource = resource.NativePointer, Format = (uint)description.Format, ResourceState = (uint)ResourceStates.Present,
                SampleCount = (uint)description.SampleDescription.Count, LevelCount = description.MipLevels,
                SampleQualityPattern = (uint)description.SampleDescription.Quality
            };
            Target = new GRBackendRenderTarget(width, height, info);
            try {
                Surface = SKSurface.Create(context, Target, GRSurfaceOrigin.TopLeft, SKColorType.Rgba8888)
                    ?? throw new InvalidOperationException("Ganesh could not wrap the DXGI buffer.");
            }
            catch {
                Target.Dispose();
                throw;
            }
        }
        catch {
            resource.Dispose();
            throw;
        }
    }

    internal GRBackendRenderTarget Target { get; }
    internal SKSurface Surface { get; }
    internal ulong LastUseFence { get; set; }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Surface.Dispose();
        Target.Dispose();
        resource.Dispose();
    }
}
