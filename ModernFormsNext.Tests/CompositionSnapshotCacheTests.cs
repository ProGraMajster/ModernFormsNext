using System.Drawing;
using ModernFormsNext.Rendering;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(InputBindingCollectionTests.Name)]
public sealed class CompositionSnapshotCacheTests
{
    [Fact]
    public void RecordedFrameKeepsItsPixelsAfterBufferChangesAndCacheDisposal()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var child = AddChild(root, 4, SKColors.Crimson);
        root.CreateControl();
        using var cache = new CompositionSnapshotCache(maxEntries: 4, byteBudget: 4096);
        using var recorder = new SKPictureRecorder();
        var canvas = recorder.BeginRecording(SKRect.Create(48, 24));
        PaintFrame(root, cache, canvas);
        using var picture = recorder.EndRecording();
        Assert.Equal(1, cache.Metrics.Created);

        using var current = new SKBitmap(48, 24);
        using var currentCanvas = new SKCanvas(current);
        child.Style.BackgroundColor = SKColors.Blue;
        child.Invalidate();
        PaintFrame(root, cache, currentCanvas);
        Assert.Equal(SKColors.Blue, current.GetPixel(8, 8));
        Assert.Equal(2, cache.Metrics.Created);
        Assert.Equal(1, cache.Metrics.Released);
        cache.Dispose();
        child.Dispose();

        using var recorded = new SKBitmap(48, 24);
        using var playback = new SKCanvas(recorded);
        playback.DrawPicture(picture);
        Assert.Equal(SKColors.Crimson, recorded.GetPixel(8, 8));
    }

    [Fact]
    public void ByteAndEntryBudgetsPermitFallbackAndDropUnusedImages()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var first = AddChild(root, 4, SKColors.Crimson);
        var second = AddChild(root, 24, SKColors.Blue);
        root.CreateControl();
        using var cache = new CompositionSnapshotCache(maxEntries: 1, byteBudget: 12 * 12 * 4);
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);
        PaintFrame(root, cache, canvas);
        PaintFrame(root, cache, canvas);

        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(8, 8));
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(28, 8));
        Assert.Equal(new CompositionSnapshotMetrics(1, 1, 0, 1, 576), cache.Metrics);
        first.Visible = false;
        second.Visible = false;
        PaintFrame(root, cache, canvas);
        Assert.Equal(new CompositionSnapshotMetrics(1, 1, 1, 0, 0), cache.Metrics);
    }

    [Fact]
    public void SmallDestinationClipDrawsTheClippedSourceWithoutKeepingAFullSnapshot()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        AddChild(root, 4, SKColors.Crimson);
        root.CreateControl();
        using var cache = new CompositionSnapshotCache(maxEntries: 2, byteBudget: 4096);
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);
        PaintFrame(root, cache, canvas);
        Assert.Equal(1, cache.Metrics.Created);
        canvas.ClipRect(new SKRect(4, 4, 10, 10));
        PaintFrame(root, cache, canvas);
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(8, 8));
        Assert.Equal(new CompositionSnapshotMetrics(1, 0, 1, 0, 0), cache.Metrics);
    }

    private static void PaintFrame(Control root, CompositionSnapshotCache cache, SKCanvas canvas)
    {
        cache.BeginFrame();
        try {
            root.PaintChildren(new PaintEventArgs(new SKImageInfo(48, 24), canvas, 1) { CompositionSnapshots = cache });
        }
        finally { cache.EndFrame(); }
    }

    private static Control AddChild(Control root, int left, SKColor color)
    {
        var child = root.Controls.Add(new Control { Bounds = new Rectangle(left, 4, 12, 12) });
        child.Style.BackgroundColor = color;
        return child;
    }

    private sealed class VisibleRoot : Control
    {
        public override bool Visible { get => true; set => base.Visible = value; }
    }
}
