using ModernFormsNext.WindowKit.Backend.Android.Accessibility;
using ModernFormsNext.WindowKit.Backend.Android.Rendering;
using ModernFormsNext.WindowKit.Platform.Accessibility;
using SkiaSharp;

namespace ModernFormsNext.WindowKit.Backend.Android.Tests;

public sealed class AndroidCurveEditorTests
{
    [Theory]
    [InlineData(1f)]
    [InlineData(2.25f)]
    public void DensityMappedTouchAndEditableVirtualPointUseSameCommittedState(float density)
    {
        using var editor = new CurveEditor { Size = new(400, 240), SnapY = .1 };
        using var surface = new SkiaControlSurface(editor);
        surface.Resize(400, 240);
        using var bitmap = new SKBitmap((int)(400 * density), (int)(240 * density));
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(density);
        surface.Render(canvas, density);
        void Touch(ControlSurfacePointerAction action, int y) => surface.ProcessPointer(7, action,
            (int)AndroidDensityConverter.ToLogical(200 * density, density),
            (int)AndroidDensityConverter.ToLogical(y * density, density));
        Touch(ControlSurfacePointerAction.Down, 120);
        Touch(ControlSurfacePointerAction.Move, 80);
        Touch(ControlSurfacePointerAction.Cancel, 80);
        Assert.Equal(2, editor.Points.Count);
        Assert.False(editor.Capture);
        Touch(ControlSurfacePointerAction.Down, 120);
        Touch(ControlSurfacePointerAction.Up, 120);
        Assert.Equal(3, editor.Points.Count);
        Assert.Equal(.5, editor.SelectedPoint!.Value.X);
        using var session = new AndroidAccessibilitySession((IPlatformAccessibilityHost)surface);
        session.Attach();
        var root = session.Root!;
        var ids = session.Children(root);
        Assert.Equal(3, ids.Count);
        var point = session.Find(ids[1])!;
        Assert.True(AndroidAccessibilityMapper.Read(point).Editable);
        Assert.True(session.Perform(ids[1], AndroidAccessibilityMapper.ActionSetText, "0.5,0.75", true));
        Assert.Equal(.75, editor.Evaluate(.5));
        Assert.Same(point, session.Find(ids[1]));
        editor.Curve = editor.Curve.Remove(editor.Points[1].Id);
        Assert.Null(session.Find(ids[1]));
    }
}
