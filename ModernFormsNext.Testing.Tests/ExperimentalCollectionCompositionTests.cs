using System.Drawing;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Rendering;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace ModernFormsNext.Testing.Tests;

[Collection("Experimental direct composition")]
public sealed class ExperimentalCollectionCompositionTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecycledCollectionUsesRealLayersAndPreservesPixels(bool constant)
    {
        var source = new string[100_000];
        for (int i = 0; i < source.Length; i++)
            source[i] = constant ? "Stable row" : $"Item {i:D6}";

        AppContext.TryGetSwitch(Control.ExperimentalDirectFormLabelsSwitch, out bool original);
        try {
            var legacy = CaptureFrames(source, mixed: false);
            var mixed = CaptureFrames(source, mixed: true);

            for (int i = 0; i < legacy.Frames.Count; i++) {
                Assert.Equal(legacy.Frames[i].Pixels, mixed.Frames[i].Pixels);
                Assert.Equal(legacy.Frames[i].Work.ControlsComposited - 1, mixed.Frames[i].Work.ControlsComposited);
                Assert.Equal(legacy.Frames[i].Work.ControlsRepainted - 2, mixed.Frames[i].Work.ControlsRepainted);
            }

            Assert.Equal(100_000, mixed.Items);
            Assert.Equal(legacy.FinalStartIndex, mixed.FinalStartIndex);
            Assert.Equal(legacy.FinalReused, mixed.FinalReused);
            Assert.Equal(legacy.SelectedIndex, mixed.SelectedIndex);
            Assert.True(mixed.FinalStartIndex > 0);
            Assert.True(mixed.FinalReused > 0);
            Assert.InRange(mixed.RealizedContainers, 1, 16);
            output.WriteLine(
                $"constant={constant}; frames={mixed.Frames.Count}; " +
                $"legacy/mixed repaints={legacy.Frames.Sum(frame => frame.Work.ControlsRepainted)}/{mixed.Frames.Sum(frame => frame.Work.ControlsRepainted)}; " +
                $"legacy/mixed compositions={legacy.Frames.Sum(frame => frame.Work.ControlsComposited)}/{mixed.Frames.Sum(frame => frame.Work.ControlsComposited)}; " +
                $"realized={mixed.RealizedContainers}; reused={mixed.FinalReused}");
        } finally {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, original);
        }
    }

    [Fact]
    public void CustomTypedTemplateMaintainsRasterPixelsAndRecycleStateWithMixedCompositionRequested()
    {
        var items = Enumerable.Range(0, 100_000).Select(index => $"Item {index:D6}").ToArray();
        AppContext.TryGetSwitch(Control.ExperimentalDirectFormLabelsSwitch, out bool original);
        try {
            var raster = CaptureFrames(items, mixed: false, customTemplate: true);
            var requested = CaptureFrames(items, mixed: true, customTemplate: true);
            Assert.Equal(raster.Frames.Count, requested.Frames.Count);
            for (int i = 0; i < raster.Frames.Count; i++)
                Assert.Equal(raster.Frames[i].Pixels, requested.Frames[i].Pixels);
            Assert.Equal(raster.FinalStartIndex, requested.FinalStartIndex);
            Assert.Equal(raster.FinalReused, requested.FinalReused);
            Assert.True(requested.FinalReused > 0);
            Assert.Equal(raster.SelectedIndex, requested.SelectedIndex);
        } finally {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, original);
        }
    }

    [Fact]
    public void RealizedCollectionLeavesReuseSnapshotsOnTheFinalCanvas()
    {
        AppContext.TryGetSwitch(Control.ExperimentalDirectFormLabelsSwitch, out bool original);
        try {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, true);
            using var host = ModernFormsTestHost.Create();
            using var form = new Form { UseSystemDecorations = true };
            form.Controls.Add(new CollectionView {
                Bounds = new Rectangle(8, 8, 172, 142),
                BackColor = SKColors.White,
                ItemSize = new Size(140, 20),
                CacheItemCount = 2,
                ItemsSource = Enumerable.Repeat("Stable row", 100_000).ToArray()
            });
            host.Show(form, 208, 164);
            using var bitmap = new SKBitmap(208, 164);
            using var canvas = new SKCanvas(bitmap);
            using var cache = new CompositionSnapshotCache(maxEntries: 16, byteBudget: 1024 * 1024);
            byte[] baseline = Paint(null);
            byte[] first = Paint(cache);
            var admitted = cache.Metrics;
            byte[] second = Paint(cache);

            Assert.Equal(baseline, first);
            Assert.Equal(first, second);
            Assert.InRange(admitted.Created, 2, 12);
            Assert.Equal(admitted.Created, cache.Metrics.Reused);

            byte[] Paint(CompositionSnapshotCache? snapshots)
            {
                canvas.Clear(SKColors.White);
                snapshots?.BeginFrame();
                try {
                    var args = new PaintEventArgs(bitmap.Info, canvas, 1d) { CompositionSnapshots = snapshots };
                    form.adapter.PaintChildren(args);
                    return bitmap.Bytes;
                } finally {
                    snapshots?.EndFrame();
                }
            }
        } finally {
            AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, original);
        }
    }

    private static Capture CaptureFrames(string[] source, bool mixed, bool customTemplate = false)
    {
        AppContext.SetSwitch(Control.ExperimentalDirectFormLabelsSwitch, mixed);
        using var host = ModernFormsTestHost.Create();
        using var form = new PaintedCollectionForm { UseSystemDecorations = true };
        var view = form.Controls.Add(new CollectionView {
            Bounds = new Rectangle(8, 8, 200, 150),
            BackColor = SKColors.White,
            ItemSize = new Size(172, 20),
            CacheItemCount = 2,
            ItemsSource = source
        });
        if (customTemplate) {
            view.DataTemplate = DataTemplate.Create<string, Label>(
                () => new Label { BackColor = SKColors.Transparent },
                (row, value) => row.Text = $"Custom {value}");
            Assert.False(view.UsesDefaultItemTemplate);
        }
        var isolated = form.Controls.Add(new Panel {
            Bounds = new Rectangle(188, 18, 68, 66), BackColor = SKColors.Teal
        });
        isolated.Controls.Add(new Label {
            Bounds = new Rectangle(3, 5, 65, 24), Text = "Isolated", BackColor = SKColors.Goldenrod, Opacity = 0.6f
        });
        var window = host.Show(form, 268, 170);
        view.SelectedIndex = 3;

        using var profiler = PerformanceProfiler.Start();
        var frames = new List<Frame>();
        foreach (int offset in new[] { 0, 40, 100, 160, 240, 280 }) {
            view.VerticalScrollProperties.Value = offset;
            using var image = window.CaptureRenderedSnapshot();
            frames.Add(new(image.CopyPixels(), profiler.Capture().Frames[^1].Work));
        }

        var virtualization = view.GetVirtualizationSnapshot();
        Assert.Equal(SKColors.Magenta, frames[^1].ReadPixel(260, 164));
        return new(frames, virtualization.ItemCount, virtualization.RealizedRange.StartIndex,
            virtualization.RealizedContainerCount, virtualization.ReusedContainerCount, view.SelectedIndex);
    }

    private sealed record Frame(byte[] Pixels, PerformanceWorkMetrics Work)
    {
        internal SKColor ReadPixel(int x, int y)
        {
            int i = (y * 268 + x) * 4;
            return new SKColor(Pixels[i + 2], Pixels[i + 1], Pixels[i], Pixels[i + 3]);
        }
    }

    private sealed record Capture(List<Frame> Frames, int Items, int FinalStartIndex,
        int RealizedContainers, long FinalReused, int SelectedIndex);

    private sealed class PaintedCollectionForm : Form
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var paint = new SKPaint { Color = SKColors.Magenta };
            e.Canvas.DrawRect(new SKRect(258, 162, 266, 168), paint);
        }
    }
}
