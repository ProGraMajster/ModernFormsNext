using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class CurveEditorTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public void RoutedDragCommitsOnceAndPointerDeleteRestoresLine(double scale)
    {
        using var host = ModernFormsTestHost.Create(new TestViewport(400, 240, scale));
        var editor = new CurveEditor { SnapX = .1, SnapY = .1 };
        host.Show(editor);
        var old = editor.Curve;
        var history = new List<CurveChangedEventArgs>();
        editor.CurveChanged += (_, e) => history.Add(e);
        var center = new Point(200, 120);
        var above = new Point(200, 78);
        host.Input.PointerDown(center);
        Assert.True(editor.Capture);
        Assert.Same(editor, host.FocusedControl);
        host.Input.Move(above);
        Assert.Same(old, editor.Curve);
        Assert.Empty(history);
        host.Input.PointerUp(above);
        Assert.False(editor.Capture);
        Assert.Equal(3, editor.Points.Count);
        Assert.Equal(.5, editor.Points[1].X, 10);
        Assert.Equal(.7, editor.Points[1].Y, 10);
        Assert.Same(old, Assert.Single(history).Before);
        Assert.Same(editor.Curve, history[0].After);
        host.Input.Click(above, MouseButtons.Right);
        Assert.Equal(old.Points, editor.Points);
        Assert.Equal(2, history.Count);
        Assert.Empty(editor.Controls);
    }

    [Theory]
    [InlineData("escape")]
    [InlineData("loss")]
    [InlineData("hide")]
    [InlineData("disable")]
    [InlineData("detach")]
    [InlineData("throw")]
    public void CanceledPreviewLeavesNoDataOrCapture(string reason)
    {
        using var host = ModernFormsTestHost.Create();
        using var panel = new Panel();
        using var editor = panel.Controls.Add(new CurveEditor { Size = new(400, 240) });
        host.Show(panel);
        var old = editor.Curve;
        int changes = 0;
        editor.CurveChanged += (_, _) => changes++;
        host.Input.PointerDown(new(200, 120));
        Assert.True(editor.Capture);
        host.Input.Move(new Point(210, 80));
        switch (reason)
        {
            case "escape": host.Input.PressKey(Keys.Escape); break;
            case "loss": host.Input.LoseCapture(); break;
            case "hide": editor.Visible = false; break;
            case "disable": editor.Enabled = false; break;
            case "detach": panel.Controls.Remove(editor); break;
            case "throw":
                editor.MouseMove += (_, _) => throw new InvalidOperationException("test");
                Assert.Throws<InvalidOperationException>(() => host.Input.Move(new Point(220, 70)));
                break;
        }
        Assert.False(editor.Capture);
        host.Input.PointerUp(new(220, 70));
        Assert.Same(old, editor.Curve);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void KeyboardEditsAndStableAccessibleValuesFollowIds()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor { SnapY = .1 };
        host.Show(editor);
        Assert.True(host.Input.Focus(editor));
        var root = editor.AccessibilityObject;
        var last = root.GetChild(1);
        host.Input.PressKey(Keys.Insert);
        Assert.Equal(3, root.GetChildCount());
        Assert.Same(last, root.GetChild(2));
        var middle = root.GetChild(1)!;
        Assert.Same(middle, root.GetFocused());
        host.Input.PressKey(Keys.Up);
        Assert.Equal(.6, editor.Evaluate(.5), 10);
        host.Input.PressKey(Keys.End);
        Assert.Same(last, root.GetSelected());
        host.Input.PressKey(Keys.Home);
        host.Input.PressKey(Keys.PageDown);
        Assert.Same(middle, root.GetSelected());
        Assert.True(middle.PerformAction(AccessibleActions.SetValue, "0.25,0.8"));
        Assert.Equal("0.25,0.8", middle.Value);
        Assert.False(middle.PerformAction(AccessibleActions.SetValue, "NaN,1"));
        Assert.Same(middle, root.GetChild(1));
        host.Input.PressKey(Keys.Delete);
        Assert.Null(middle.Parent);
        Assert.False(middle.PerformAction(AccessibleActions.Increment));
        Assert.Equal(2, editor.Points.Count);
    }

    [Fact]
    public void ReentrantReplacementWinsAndSkipsStaleSelection()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor);
        var before = editor.Curve;
        int selections = 0;
        editor.SelectedPointChanged += (_, _) => selections++;
        editor.CurveChanged += (_, e) => { if (e.After.Points.Count == 3) editor.Curve = before; };
        host.Input.Click(editor);
        Assert.Same(before, editor.Curve);
        Assert.Equal(1, selections);
        Assert.False(editor.Capture);
    }

    [Fact]
    public void OverlayChangesPixelsWithoutRebuildingCurveAndViewportDoesNotEdit()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor { ShowGrid = false, Interpolation = CurveInterpolation.Smooth };
        var window = host.Show(editor, 400, 240);
        var model = editor.Curve;
        using var plain = window.CaptureRenderedSnapshot();
        int count = editor.PathBuilds;
        Assert.True(count > 0);
        editor.Histogram = [1, 0];
        using var bars = window.CaptureRenderedSnapshot();
        Assert.NotEqual(plain.GetPixel(80, 100), bars.GetPixel(80, 100));
        Assert.Equal(plain.GetPixel(320, 100), bars.GetPixel(320, 100));
        Assert.Equal(count, editor.PathBuilds);
        editor.RightToLeft = RightToLeft.Yes;
        using var mirrored = window.CaptureRenderedSnapshot();
        Assert.Equal(bars.GetPixel(80, 100), mirrored.GetPixel(320, 100));
        editor.Zoom = 2;
        editor.PanX = .75;
        editor.PanY = .25;
        editor.ShowLabels = true;
        window.SetRenderScale(2.25);
        host.Resize(440, 320);
        using var scaled = window.CaptureRenderedSnapshot();
        Assert.True(editor.PathBuilds > count);
        Assert.Same(model, editor.Curve);
        Assert.Equal(.15625, editor.Evaluate(.25));
    }

    [Fact]
    public void ReparentDuringReleaseAndThrowAfterCommitCannotResumeAnOldEdit()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var other = panel.Controls.Add(new Panel { Left = 400, Width = 320, Height = 240 });
        var editor = panel.Controls.Add(new CurveEditor());
        host.Show(panel);
        var before = editor.Curve;
        editor.MouseUp += (_, _) => { panel.Controls.Remove(editor); other.Controls.Add(editor); };
        host.Input.Click(editor);
        Assert.Same(before, editor.Curve);
        Assert.False(editor.Capture);
        editor.CurveChanged += (_, _) => throw new InvalidOperationException("listener");
        Assert.Throws<InvalidOperationException>(() => editor.Curve = before.Move(1, 0, .25));
        Assert.Equal(.25, editor.Evaluate(0));
        Assert.False(editor.Capture);
    }

    [Fact]
    public void SnappingAtDomainEndsAndDuplicateInsertionRespectLogicalOrdering()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor { SnapX = .5, SnapY = .3 };
        host.Show(editor, 400, 240);
        host.Input.Click(editor);
        var saved = editor.Curve;
        host.Input.Click(new Point(200, 45));
        Assert.Same(saved, editor.Curve);
        host.Input.PressKey(Keys.Up);
        host.Input.PressKey(Keys.Up);
        Assert.Equal(1, editor.SelectedPoint!.Value.Y);
        editor.RightToLeft = RightToLeft.Yes;
        editor.SnapX = .1;
        host.Input.PressKey(Keys.Left);
        Assert.Equal(.6, editor.SelectedPoint!.Value.X, 10);
        Assert.Equal(3, editor.Points.Count);
    }

    [Fact]
    public void HighContrastRepaintsThePlotWithoutChangingAuthoredColorsOrShape()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor { ShowGrid = false };
        editor.Style.BackgroundColor = SKColors.Coral;
        editor.Style.ForegroundColor = SKColors.Navy;
        var window = host.Show(editor, 400, 240);
        using var original = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Coral, original.GetPixel(90, 80));
        var before = editor.Curve;
        host.Services.Settings.SetPreferences(new PlatformColorValues
        {
            ContrastPreference = ColorContrastPreference.High,
            BackgroundColor = Color.Black,
            ForegroundColor = Color.White
        });
        using var contrast = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Black, contrast.GetPixel(90, 80));
        Assert.Equal(SKColors.White, contrast.GetPixel(200, 119));
        Assert.Equal(SKColors.Navy, editor.Style.ForegroundColor);
        editor.Histogram = [1, 0];
        using var overlay = window.CaptureRenderedSnapshot();
        Assert.InRange(overlay.GetPixel(90, 80).Red, (byte)90, (byte)130);
        Assert.Equal(SKColors.White, overlay.GetPixel(200, 119));
        editor.Histogram = null;
        host.Services.Settings.SetPreferences();
        using var restored = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Coral, restored.GetPixel(90, 80));
        Assert.Same(before, editor.Curve);
    }

    [Fact]
    public void HidingFromAChangeHandlerStopsObsoleteSelectionNotification()
    {
        using var host = ModernFormsTestHost.Create();
        var editor = new CurveEditor();
        host.Show(editor);
        int selections = 0;
        editor.CurveChanged += (_, _) => editor.Visible = false;
        editor.SelectedPointChanged += (_, _) => selections++;
        host.Input.Click(editor);
        Assert.Equal(3, editor.Points.Count);
        Assert.Equal(0, selections);
        Assert.False(editor.Capture);
    }

    [Fact]
    public void GridAnchorsAndEndpointsRemainExactAtBothFloatingPointExtremes()
    {
        using var host = ModernFormsTestHost.Create();
        const double max = double.MaxValue;
        var editor = new CurveEditor {
            Curve = new([new(1, -max, 0), new(2, max, 2 * double.Epsilon)], -max, max, 0, 2 * double.Epsilon),
            SnapX = max / 2, SnapY = double.Epsilon
        };
        host.Show(editor, 400, 240);
        host.Input.Click(new Point(291, 120));
        Assert.Equal(max / 2, editor.Points[1].X);
        Assert.Equal(double.Epsilon, editor.Points[1].Y);
        host.Input.PressKey(Keys.Up);
        Assert.Equal(2 * double.Epsilon, editor.Points[1].Y);
        host.Input.PressKey(Keys.Left);
        Assert.Equal(0, editor.Points[1].X);
        host.Input.PressKey(Keys.Left);
        Assert.Equal(-max / 2, editor.Points[1].X);
    }
}
