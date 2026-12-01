using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidGpuWindowTargetTests
{
    [Fact]
    public void DetachRevokesAnOutstandingFrameAndAdvancesTheNextHostGeneration()
    {
        var old = new Drawable();
        var replacement = new Drawable();
        Drawable? current = old;
        using var window = new AndroidGpuWindowTarget(() => current, () => { });
        Assert.Equal(1, window.BeginFrame()!.Value.Generation);
        window.Detach();
        current = replacement;
        Assert.False(old.Released);
        Assert.False(window.EndFrame(true));
        Assert.False(old.Presented);
        Assert.True(old.Released);
        Assert.Equal(2, window.BeginFrame()!.Value.Generation);
        Assert.True(window.EndFrame(true));
        Assert.True(replacement.Presented);
        window.Dispose();
        Assert.True(replacement.Released);
    }

    [Fact]
    public void WaitsForAnAttachedDrawableAndKeepsTheSameAdapterAcrossResize()
    {
        Drawable? attached = null;
        int creations = 0;
        using var window = new AndroidGpuWindowTarget(() => { creations++; return attached; }, () => { });
        Assert.Null(window.BeginFrame());
        attached = new Drawable();
        Assert.Equal(1, window.BeginFrame()!.Value.Generation);
        Assert.True(window.EndFrame(true));
        attached.Generation++;
        Assert.Equal(2, window.BeginFrame()!.Value.Generation);
        Assert.False(window.EndFrame(false));
        Assert.Equal(2, creations);
    }

    private sealed class Drawable : IGpuRenderTarget
    {
        private readonly SKSurface surface = SKSurface.Create(new SKImageInfo(10, 10))!;
        internal long Generation { get; set; } = 1;
        internal bool Released { get; private set; }
        internal bool Presented { get; private set; }
        public GpuTargetFrame? BeginFrame() => new(surface.Canvas, new(10, 10), Generation, null, null, null);
        public bool EndFrame(bool present) => Presented = present;
        public void Dispose() { Released = true; surface.Dispose(); }
    }
}
