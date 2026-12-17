using System.Drawing;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Rendering;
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
        Assert.Equal(new CompositionSnapshotMetrics(1, 1, 0, 1, 576) { CopiedBytes = 576, DeniedByBudget = 2 },
            cache.Metrics with { CreationWallMs = 0 });
        first.Visible = false;
        second.Visible = false;
        PaintFrame(root, cache, canvas);
        Assert.Equal(new CompositionSnapshotMetrics(1, 1, 1, 0, 0) { CopiedBytes = 576, DeniedByBudget = 2 },
            cache.Metrics with { CreationWallMs = 0 });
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
        Assert.Equal(new CompositionSnapshotMetrics(1, 0, 1, 0, 0) { CopiedBytes = 576 },
            cache.Metrics with { CreationWallMs = 0 });
    }

    [Fact]
    public void AdaptiveAdmissionCopiesTheStableLayerAndKeepsTheChangingLayerOnTheBitmapPath()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        AddChild(root, 4, SKColors.Crimson);
        var changing = AddChild(root, 24, SKColors.Blue);
        root.CreateControl();
        using var cache = new CompositionSnapshotCache(maxEntries: 4, byteBudget: 4096,
            admission: CompositionSnapshotAdmission.Adaptive);
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);

        for (int frame = 0; frame < 12; frame++) {
            var color = frame % 2 == 0 ? SKColors.Blue : SKColors.Lime;
            changing.Style.BackgroundColor = color;
            changing.Invalidate();
            PaintFrame(root, cache, canvas);
            Assert.Equal(SKColors.Crimson, bitmap.GetPixel(8, 8));
            Assert.Equal(color, bitmap.GetPixel(28, 8));
        }

        Assert.Equal(1, cache.Metrics.Created);
        Assert.Equal(9, cache.Metrics.Reused);
        Assert.Equal(14, cache.Metrics.DeferredForStability);
        Assert.Equal(576, cache.Metrics.CopiedBytes);
    }

    [Fact]
    public void TrackingAnUnstableLayerCanConsumeTheLastEntryWithoutOwningAnImage()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var unstable = AddChild(root, 4, SKColors.Crimson);
        AddChild(root, 24, SKColors.Blue);
        root.CreateControl();
        using var oneEntry = new CompositionSnapshotCache(1, 4096, CompositionSnapshotAdmission.Adaptive);
        using var twoEntries = new CompositionSnapshotCache(2, 4096, CompositionSnapshotAdmission.Adaptive);
        using var split = new CompositionSnapshotCache(1, 4096, CompositionSnapshotAdmission.Adaptive, maxObservers: 2);
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);

        for (int frame = 0; frame < 5; frame++) {
            unstable.Style.BackgroundColor = frame % 2 == 0 ? SKColors.Lime : SKColors.Crimson;
            unstable.Invalidate();
            PaintFrame(root, oneEntry, canvas);
            PaintFrame(root, twoEntries, canvas);
            PaintFrame(root, split, canvas);
            Assert.Equal(SKColors.Blue, bitmap.GetPixel(28, 8));
        }

        Assert.Equal(0, oneEntry.Metrics.Created);
        Assert.Equal(5, oneEntry.Activity.DeniedEntryLimit);
        Assert.Equal(5, oneEntry.Activity.ObservationEntriesAtDenialTotal);
        Assert.Equal(0, oneEntry.Activity.DeniedReservation);
        Assert.Equal(4, oneEntry.Activity.DeferredAfterRevision);
        Assert.Equal(1, twoEntries.Metrics.Created);
        Assert.Equal(2, twoEntries.Metrics.Reused);
        Assert.Equal(576, twoEntries.Metrics.OwnedBytes);
        Assert.Equal(1, split.Metrics.Created);
        Assert.Equal(2, split.Metrics.Reused);
        Assert.Equal(1, split.Activity.CurrentObservationEntries);
        Assert.Equal(576, split.Metrics.OwnedBytes);
    }

    [Fact]
    public void SplitLimitsKeepTheActiveImageCapAndFallBackAfterRevision()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var first = AddChild(root, 4, SKColors.Crimson);
        AddChild(root, 24, SKColors.Blue);
        root.CreateControl();
        using var cache = new CompositionSnapshotCache(1, 4096, CompositionSnapshotAdmission.Adaptive, maxObservers: 2);
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);

        for (int i = 0; i < 4; i++)
            PaintFrame(root, cache, canvas);

        Assert.Equal(1, cache.Metrics.RetainedImages);
        Assert.Equal(2, cache.Activity.DeniedActiveImageLimit);
        Assert.Equal(1, cache.Activity.CurrentObservationEntries);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(28, 8));

        first.Style.BackgroundColor = SKColors.Lime;
        first.Invalidate();
        PaintFrame(root, cache, canvas);
        Assert.Equal(1, cache.Metrics.Released);
        Assert.Equal(1, cache.Metrics.RetainedImages);
        Assert.Equal(576, cache.Metrics.OwnedBytes);
        Assert.Equal(SKColors.Lime, bitmap.GetPixel(8, 8));
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(28, 8));
    }

    [Fact]
    public void EarlyRetirementRequiresSixStableFramesBeforeReentry()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var child = AddChild(root, 4, SKColors.Crimson);
        root.CreateControl();
        using var cache = new CompositionSnapshotCache(maxEntries: 4, byteBudget: 4096,
            admission: CompositionSnapshotAdmission.Adaptive);
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);

        for (int frame = 0; frame < 3; frame++)
            PaintFrame(root, cache, canvas);
        Assert.Equal(1, cache.Metrics.Created);

        child.Style.BackgroundColor = SKColors.Blue;
        child.Invalidate();
        for (int frame = 0; frame < 5; frame++)
            PaintFrame(root, cache, canvas);
        Assert.Equal(1, cache.Metrics.Created);
        Assert.Equal(1, cache.Metrics.Released);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(8, 8));

        PaintFrame(root, cache, canvas);
        Assert.Equal(2, cache.Metrics.Created);
        Assert.Equal(576, cache.Metrics.OwnedBytes);
    }

    [Fact]
    public void AdaptiveAdmissionRequiresAnotherFrameForAMajorityOfTheByteBudget()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        AddChild(root, 4, SKColors.Crimson);
        root.CreateControl();
        using var cache = new CompositionSnapshotCache(maxEntries: 2, byteBudget: 1000,
            admission: CompositionSnapshotAdmission.Adaptive);
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);

        for (int frame = 0; frame < 3; frame++)
            PaintFrame(root, cache, canvas);
        Assert.Equal(0, cache.Metrics.Created);

        PaintFrame(root, cache, canvas);
        Assert.Equal(1, cache.Metrics.Created);
        Assert.Equal(576, cache.Metrics.OwnedBytes);
    }

    [Fact]
    public void WindowsShareCreditAndPressureKeepsBitmapFallbackCorrect()
    {
        const int ImageBytes = 12 * 12 * 4;
        var budget = new RenderResourceBudget(new(new(ImageBytes, 0), new(ImageBytes, 0)));
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        AddChild(root, 4, SKColors.Crimson);
        root.CreateControl();
        using var first = new CompositionSnapshotCache(2, budget.CreateOwner().OpenGeneration());
        using var second = new CompositionSnapshotCache(2, budget.CreateOwner().OpenGeneration());
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);

        PaintFrame(root, first, canvas);
        PaintFrame(root, second, canvas);
        Assert.Equal(1, first.Metrics.Created);
        Assert.Equal(1, second.Metrics.DeniedByBudget);
        Assert.Equal(ImageBytes, budget.Charged.Cpu);

        budget.UpdateLimits(new(new(ImageBytes, 0), new(0, 0)));
        PaintFrame(root, first, canvas);
        Assert.Equal(1, first.Metrics.Released);
        Assert.Equal(0, budget.Charged.Cpu);
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(8, 8));

        budget.UpdateLimits(new(new(ImageBytes, 0), new(ImageBytes, 0)));
        PaintFrame(root, second, canvas);
        Assert.Equal(1, second.Metrics.Created);
        Assert.Equal(ImageBytes, budget.Charged.Cpu);
    }

    [Fact]
    public void SplitObserverLimitRemainsBoundedWhenPressureReleasesActiveImages()
    {
        const int ImageBytes = 12 * 12 * 4;
        var budget = new RenderResourceBudget(new(new(4 * ImageBytes, 0), new(4 * ImageBytes, 0)));
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        AddChild(root, 4, SKColors.Crimson);
        AddChild(root, 24, SKColors.Blue);
        root.CreateControl();
        using var cache = new CompositionSnapshotCache(2, budget.CreateOwner().OpenGeneration(),
            CompositionSnapshotAdmission.Adaptive, maxObservers: 1);
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);

        for (int i = 0; i < 6; i++)
            PaintFrame(root, cache, canvas);
        Assert.Equal(2, cache.Metrics.RetainedImages);

        budget.UpdateLimits(new(new(4 * ImageBytes, 0), new(0, 0)));
        PaintFrame(root, cache, canvas);
        Assert.Equal(2, cache.Metrics.Released);
        Assert.Equal(1, cache.Activity.CurrentObservationEntries);
        Assert.Equal(0, budget.Charged.Cpu);
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(8, 8));
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(28, 8));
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
