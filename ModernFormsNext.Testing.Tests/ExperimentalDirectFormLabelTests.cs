using System.Drawing;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Drawing;
using ModernFormsNext.Renderers;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

[CollectionDefinition("Experimental direct composition", DisableParallelization = true)]
public sealed class ExperimentalDirectCompositionCollection;

[Collection("Experimental direct composition")]
public sealed class ExperimentalDirectFormLabelTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StockLabelsMatchLegacyPixelsAndAvoidTheirClientBacking(bool managedChrome)
    {
        AppContext.TryGetSwitch(Control.ExperimentalDirectFormLabelsSwitch, out bool original);
        try {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, false);
            using var host = ModernFormsTestHost.Create();
            var form = new Form { UseSystemDecorations = !managedChrome };
            var back = NewLabel(SKColors.White, new Rectangle(11, 12, 86, 24), "Behind");
            var front = NewLabel(SKColors.Gold, new Rectangle(48, 20, 84, 23), "Front");
            var clipped = NewLabel(SKColors.Teal, new Rectangle(-7, 45, 37, 22), "Left");
            form.Controls.Add(front);
            form.Controls.Add(back);
            form.Controls.Add(clipped);
            var window = host.Show(form, 172, 112);
            using var profiler = PerformanceProfiler.Start();
            using var legacy = window.CaptureRenderedSnapshot();
            Assert.True(Assert.Single(profiler.Capture().Frames).Work.ControlsRepainted >= 4);

            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, true);
            using var direct = window.CaptureRenderedSnapshot();
            Assert.Equal(legacy.CopyPixels(), direct.CopyPixels());
            var work = profiler.Capture().Frames[^1].Work;
            Assert.Equal(0, work.ControlsRepainted);
            Assert.True(work.ControlsComposited >= 3);
            Assert.True(work.ControlsVisited >= 3);

            front.Location = new Point(87, 30);
            front.Text = "Moved";
            clipped.Hide();
            using var movedDirect = window.CaptureRenderedSnapshot();
            Assert.Equal(0, profiler.Capture().Frames[^1].Work.ControlsRepainted);
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, false);
            using var movedLegacy = window.CaptureRenderedSnapshot();
            Assert.Equal(movedLegacy.CopyPixels(), movedDirect.CopyPixels());
            Assert.True(profiler.Capture().Frames[^1].Work.ControlsRepainted >= 3);
            Assert.NotEqual(legacy.CopyPixels(), movedDirect.CopyPixels());
        } finally {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, original);
        }
    }

    [Theory]
    [InlineData("derived")]
    [InlineData("renderer")]
    [InlineData("opacity")]
    [InlineData("clip")]
    [InlineData("high-dpi")]
    public void IneligibleClientsKeepTheExistingRasterPaint(string exclusion)
    {
        AppContext.TryGetSwitch(Control.ExperimentalDirectFormLabelsSwitch, out bool original);
        using var rendererProbe = new Label();
        var originalRenderer = RenderManager.GetRenderer<Renderer>(rendererProbe)!;
        try {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, true);
            using var host = ModernFormsTestHost.Create();
            var form = new Form { UseSystemDecorations = true };
            Label label = exclusion == "derived" ? new DerivedLabel() : NewLabel(SKColors.White, new Rectangle(10, 10, 96, 25), "Text");
            switch (exclusion) {
                case "renderer":
                    RenderManager.SetRenderer<Label>(new DerivedRenderer());
                    break;
                case "opacity":
                    label.Opacity = 0.75f;
                    break;
                case "clip":
                    label.ClipGeometry = new EllipseGeometry(new RectangleF(0, 0, 84, 20));
                    break;
            }
            form.Controls.Add(label);
            var window = host.Show(form, new TestViewport(150, 100, exclusion == "high-dpi" ? 1.25 : 1));
            using var profiler = PerformanceProfiler.Start();
            using var optedIn = window.CaptureRenderedSnapshot();
            Assert.True(Assert.Single(profiler.Capture().Frames).Work.ControlsRepainted >= 2);

            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, false);
            using var legacy = window.CaptureRenderedSnapshot();
            Assert.Equal(legacy.CopyPixels(), optedIn.CopyPixels());
        } finally {
            RenderManager.SetRenderer<Label>(originalRenderer);
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, original);
        }
    }

    [Fact]
    public void OpaqueRgbaTargetPreservesTheOuterDamageClip()
    {
        AppContext.TryGetSwitch(Control.ExperimentalDirectFormLabelsSwitch, out bool original);
        try {
            using var host = ModernFormsTestHost.Create();
            var form = new Form { UseSystemDecorations = true };
            form.Controls.Add(NewLabel(SKColors.White, new Rectangle(3, 5, 95, 29), "Clipped text"));
            host.Show(form, 128, 72);
            var info = new SKImageInfo(128, 72, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using var legacy = PaintOpaqueFrame(form, info, false);
            var client = Assert.IsAssignableFrom<Control>(form.Controls[0].Parent);
            var legacyBacking = client.GetBackBuffer();
            using var direct = PaintOpaqueFrame(form, info, true);

            Assert.NotSame(legacyBacking, client.GetBackBuffer());
            Assert.Equal(legacy.Pixels, direct.Pixels);
            Assert.Equal(SKColors.Magenta, direct.GetPixel(7, 9));
            Assert.Equal(SKColors.Magenta, direct.GetPixel(42, 13));
            Assert.Contains(direct.Pixels, color => color != SKColors.Magenta);
        } finally {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, original);
        }
    }

    private static SKBitmap PaintOpaqueFrame(Form form, SKImageInfo info, bool direct)
    {
        AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, direct);
        var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Magenta);
        canvas.ClipRect(new SKRect(8, 8, 42, 22));
        form.adapter.PaintChildren(new PaintEventArgs(info, canvas, 1d));
        return bitmap;
    }

    private static Label NewLabel(SKColor color, Rectangle bounds, string text)
    {
        var label = new Label { Bounds = bounds, Text = text };
        label.Style.BackgroundColor = color;
        return label;
    }

    private sealed class DerivedRenderer : LabelRenderer;
    private sealed class DerivedLabel : Label;
}
