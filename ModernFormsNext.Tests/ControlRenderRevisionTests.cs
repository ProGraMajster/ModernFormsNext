using System.Drawing;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Tests;

[Collection(InputBindingCollectionTests.Name)]
public sealed class ControlRenderRevisionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InvalidationDuringEitherPaintHookSurvivesItsPass(bool invalidateFromBackground)
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var child = root.Controls.Add(new SelfInvalidatingControl(invalidateFromBackground)
            { Bounds = new Rectangle(4, 4, 12, 12) });
        root.CreateControl();
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);

        root.PaintChildren(args);
        Assert.True(child.NeedsPaint);
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(8, 8));

        root.PaintChildren(args);
        Assert.False(child.NeedsPaint);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(8, 8));
        Assert.Equal(2, child.PaintCount);
    }

    [Fact]
    public void MoveRevisesPlacementAndAncestorPixelsWithoutRevisingLocalContent()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var parent = root.Controls.Add(new Control { Size = root.Size });
        var child = parent.Controls.Add(new Control { Bounds = new Rectangle(4, 4, 12, 12) });
        parent.Style.BackgroundColor = SKColors.White;
        child.Style.BackgroundColor = SKColors.Crimson;
        root.CreateControl();
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);

        root.PaintChildren(args);
        var childContent = child.RenderContentRevision;
        var childComposition = child.RenderCompositionRevision;
        var childPixels = child.CachedPixelRevision;
        var parentContent = parent.RenderContentRevision;
        var parentPixels = parent.CachedPixelRevision;

        child.Left = 24;
        Assert.False(child.NeedsPaint);
        Assert.True(parent.NeedsPaint);
        root.PaintChildren(args);

        Assert.Equal(childContent, child.RenderContentRevision);
        Assert.NotEqual(childComposition, child.RenderCompositionRevision);
        Assert.Equal(childPixels, child.CachedPixelRevision);
        Assert.Equal(parentContent, parent.RenderContentRevision);
        Assert.NotEqual(parentPixels, parent.CachedPixelRevision);
        Assert.False(parent.NeedsPaint);
        Assert.Equal(SKColors.White, bitmap.GetPixel(8, 8));
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(28, 8));
    }

    [Fact]
    public void PartialDescendantRepaintRevisesAncestorPixelsAndPreservesUnchangedArea()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var parent = root.Controls.Add(new Control { Size = root.Size });
        var child = parent.Controls.Add(new Control { Bounds = new Rectangle(4, 4, 12, 12) });
        parent.Style.BackgroundColor = SKColors.White;
        child.Style.BackgroundColor = SKColors.Crimson;
        root.CreateControl();
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        root.PaintChildren(args);
        var parentContent = parent.RenderContentRevision;
        var parentComposition = parent.RenderCompositionRevision;
        var parentPixels = parent.CachedPixelRevision;

        child.Style.BackgroundColor = SKColors.Blue;
        child.Invalidate();
        canvas.ClipRect(new SKRect(4, 4, 14, 14));
        root.PaintChildren(args);

        Assert.Equal(parentContent, parent.RenderContentRevision);
        Assert.Equal(parentComposition, parent.RenderCompositionRevision);
        Assert.NotEqual(parentPixels, parent.CachedPixelRevision);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(8, 8));
        Assert.Equal(SKColors.Crimson, bitmap.GetPixel(15, 15));
        Assert.Equal(SKColors.White, bitmap.GetPixel(28, 8));
    }

    [Fact]
    public void AncestorRetriesItsWholeBufferAfterDescendantPaintSucceedsButAncestorFails()
    {
        using var root = new VisibleRoot { Size = new Size(48, 24) };
        var parent = root.Controls.Add(new FailingContainer { Size = root.Size });
        var child = parent.Controls.Add(new Control { Bounds = new Rectangle(4, 4, 12, 12) });
        parent.Style.BackgroundColor = SKColors.White;
        child.Style.BackgroundColor = SKColors.Crimson;
        root.CreateControl();
        using var bitmap = new SKBitmap(48, 24);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        root.PaintChildren(args);

        parent.FailAfterChildren = true;
        child.Style.BackgroundColor = SKColors.Blue;
        child.Invalidate();
        Assert.Throws<InvalidOperationException>(() => root.PaintChildren(args));
        Assert.False(child.NeedsPaint);
        Assert.True(parent.NeedsPaint);

        root.PaintChildren(args);
        Assert.False(parent.NeedsPaint);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(8, 8));
        Assert.Equal(SKColors.White, bitmap.GetPixel(28, 8));
    }

    private sealed class FailingContainer : Control
    {
        internal bool FailAfterChildren { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!FailAfterChildren)
                return;
            FailAfterChildren = false;
            e.Canvas.Clear(SKColors.Lime);
            throw new InvalidOperationException("Interrupted after painting the children.");
        }
    }

    private sealed class VisibleRoot : Control
    {
        public override bool Visible { get => true; set => base.Visible = value; }
    }

    private sealed class SelfInvalidatingControl(bool invalidateFromBackground) : Control
    {
        private bool invalidated;
        internal int PaintCount { get; private set; }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (invalidateFromBackground)
                InvalidateOnce();
            base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Canvas.Clear(++PaintCount == 1 ? SKColors.Crimson : SKColors.Blue);
            if (!invalidateFromBackground)
                InvalidateOnce();
        }

        private void InvalidateOnce()
        {
            if (invalidated)
                return;
            invalidated = true;
            Invalidate();
        }
    }
}
