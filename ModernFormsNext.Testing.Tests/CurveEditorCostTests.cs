using System.Diagnostics;
using System.Drawing;
using ModernFormsNext.Renderers;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace ModernFormsNext.Testing.Tests;

public sealed class CurveEditorCostTests(ITestOutputHelper output)
{
    [Fact]
    public void MaximumCurveReusesStaticGeometryAndDoesNotCopyEveryPointDuringDrag()
    {
        using var host = ModernFormsTestHost.Create();
        var model = new CurveModel(Enumerable.Range(0, 4096).Select(i => new CurvePoint(i + 1, i / 4095d, .5)),
            interpolation: CurveInterpolation.Smooth);
        var editor = new CurveEditor { Curve = model, Histogram = Enumerable.Repeat(.25, 4096).ToArray(), ShowLabels = true };
        host.Show(editor, 400, 240);
        using var bitmap = new SKBitmap(400, 240);
        using var canvas = new SKCanvas(bitmap);
        var args = new PaintEventArgs(bitmap.Info, canvas, 1);
        void Paint() => RenderManager.Render(editor, args);
        for (int i = 0; i < 4; i++) Paint();
        int builds = editor.PathBuilds;
        long start = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 12; i++) Paint();
        long staticBytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        output.WriteLine($"12 static renders: {staticBytes} managed bytes, {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms");
        Assert.Equal(builds, editor.PathBuilds);
        Assert.Equal(0, staticBytes);

        host.Input.PointerDown(new(200, 120));
        host.Input.Move(new Point(200, 119));
        Assert.True(editor.Capture);
        start = Stopwatch.GetTimestamp();
        bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 32; i++) host.Input.Move(new Point(200, 118 - i));
        long dragBytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        output.WriteLine($"32 routed moves: {dragBytes} managed bytes, {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms");
        Assert.True(dragBytes < 32 * 32768, $"Drag allocated {dragBytes} bytes.");
        Assert.Same(model, editor.Curve);
        Paint();
        Assert.True(editor.PathBuilds > builds);
        builds = editor.PathBuilds;
        Paint();
        Assert.Equal(builds, editor.PathBuilds);
        host.Input.PointerUp(new(200, 87));
        Assert.Equal(4096, editor.Points.Count);
        Assert.Single(editor.Points, point => point.Y > .5);
        Assert.False(editor.Capture);
    }
}
