using System.Drawing;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Drawing;
using ModernFormsNext.Renderers;
using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;
using Rect = ModernFormsNext.WindowKit.Rect;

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
    [InlineData("derived", 1d)]
    [InlineData("renderer", 1d)]
    [InlineData("opacity", 1d)]
    [InlineData("clip", 1d)]
    [InlineData("high-dpi", 1.25)]
    [InlineData("high-dpi", 1.5)]
    [InlineData("high-dpi", 1.75)]
    [InlineData("high-dpi", 2d)]
    [InlineData("high-dpi", 2.25)]
    public void IneligibleClientsKeepTheExistingRasterPaint(string exclusion, double renderScale)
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
            var window = host.Show(form, new TestViewport(150, 100, renderScale));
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

    [Fact]
    public void MixedFormDrawsOpaquePanelsAndUsesExistingRasterLeaves()
    {
        AppContext.TryGetSwitch(Control.ExperimentalDirectFormLabelsSwitch, out bool original);
        try {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, false);
            using var host = ModernFormsTestHost.Create();
            using var image = new SKBitmap(8, 8);
            image.Erase(SKColors.Crimson);
            var form = new Form { UseSystemDecorations = true };
            var panel = form.Controls.Add(new Panel { Bounds = new Rectangle(8, 8, 94, 70), BackColor = SKColors.Teal });
            var label = panel.Controls.Add(NewLabel(SKColors.White, new Rectangle(54, 2, 70, 24), "Clipped label"));
            var nested = panel.Controls.Add(new Panel { Bounds = new Rectangle(9, 8, 45, 50), BackColor = SKColors.Beige });
            var picture = nested.Controls.Add(new PictureBox {
                Bounds = new Rectangle(2, 3, 35, 29), Image = image, BackColor = SKColors.DarkBlue
            });
            var button = form.Controls.Add(new Button {
                Bounds = new Rectangle(89, 39, 68, 34), Text = "Go", BackColor = SKColors.Goldenrod
            });
            button.Style.Border.Radius = 0;
            button.Style.Border.Width = 0;
            var window = host.Show(form, 172, 102);
            using var profiler = PerformanceProfiler.Start();
            using var raster = window.CaptureRenderedSnapshot();
            Assert.Equal(6, Assert.Single(profiler.Capture().Frames).Work.ControlsRepainted);

            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, true);
            button.Invalidate();
            picture.Invalidate();
            using var mixed = window.CaptureRenderedSnapshot();
            Assert.Equal(2, profiler.Capture().Frames[^1].Work.ControlsRepainted);
            Assert.Equal(raster.CopyPixels(), mixed.CopyPixels());

            // A non-opaque layer can change blending across the enclosing group.
            label.Opacity = .6f;
            panel.Invalidate();
            using var isolated = window.CaptureRenderedSnapshot();
            Assert.True(profiler.Capture().Frames[^1].Work.ControlsRepainted >= 3);
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, false);
            using var isolatedReference = window.CaptureRenderedSnapshot();
            Assert.Equal(isolatedReference.CopyPixels(), isolated.CopyPixels());
        } finally {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, original);
        }
    }

    [Fact]
    public void HardwareGlyphLayerKeepsRasterWhileItsPanelDrawsDirectly()
    {
        AppContext.TryGetSwitch(Control.ExperimentalDirectFormLabelsSwitch, out bool original);
        try {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, false);
            using var host = ModernFormsTestHost.Create();
            var form = new Form(new HardwarePolicyOnRasterBackend()) { UseSystemDecorations = true };
            var panel = form.Controls.Add(new Panel { Bounds = new Rectangle(8, 8, 108, 48), BackColor = SKColors.Beige });
            var label = panel.Controls.Add(NewLabel(SKColors.Navy, new Rectangle(3, 4, 98, 26), "Raster glyphs"));
            var window = host.Show(form, 132, 70);
            using var profiler = PerformanceProfiler.Start();
            using var raster = window.CaptureRenderedSnapshot();
            Assert.Equal(3, Assert.Single(profiler.Capture().Frames).Work.ControlsRepainted);

            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, true);
            label.Invalidate();
            using var mixed = window.CaptureRenderedSnapshot();
            Assert.Equal(1, profiler.Capture().Frames[^1].Work.ControlsRepainted);
            Assert.Equal(raster.CopyPixels(), mixed.CopyPixels());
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

    // Test the composition decision while retaining TestHost's real raster framebuffer.
    private sealed class HardwarePolicyOnRasterBackend : IRenderingBackend
    {
        private readonly SoftwareRenderingBackend raster = new(new RenderingSelection(RenderingMode.Software));
        public ActiveRenderingSelection Active => new(RenderingMode.Hardware, HardwareRenderingBackend.OpenGL);
        public IWindowRenderSurface CreateSurface(ITopLevelImpl window) => new HardwarePolicyOnRasterSurface(raster.CreateSurface(window));
    }

    private sealed class HardwarePolicyOnRasterSurface(IWindowRenderSurface raster) : IWindowRenderSurface
    {
        public RenderingDiagnostics Diagnostics => raster.Diagnostics with {
            RequestedMode = RenderingMode.Hardware,
            ActiveMode = RenderingMode.Hardware,
            ActiveHardwareBackend = HardwareRenderingBackend.OpenGL
        };
        public IRenderFrame? AcquireFrame(Rect damage) => raster.AcquireFrame(damage);
        public void Dispose() => raster.Dispose();
    }
}
