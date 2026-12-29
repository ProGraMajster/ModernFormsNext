using Xunit;
using static ModernFormsNext.ControlSurfacePointerAction;

namespace ModernFormsNext.Tests;

[Collection(DefaultAnimationSchedulerCollection.Name)]
public sealed class SurfacePointerCompositionTests
{
    [Fact]
    public void NewerDownDuringCompositionOwnsCaptureUntilSingleRelease()
    {
        using var editor = new TextBox();
        using var surface = StartComposition(editor);
        var events = new List<string>();
        editor.MouseDown += (_, e) => events.Add($"down {e.PointerId} at {e.X}");
        editor.Click += (_, _) => events.Add("click");
        editor.MouseUp += (_, e) => events.Add($"up {e.PointerId} at {e.X}");
        OnFinish(surface, () => surface.ProcessPointer(7, Down, 100, 10));

        surface.ProcessPointer(7, Down, 10, 10);

        Assert.Same(editor, surface.SelectedControl);
        Assert.True(editor.Capture);
        Assert.Equal(1, surface.ActivePointerCount);
        Assert.Equal(["down 7 at 100"], events);
        // Only the nested origin keeps this move within the tap threshold.
        surface.ProcessPointer(7, Move, 101, 10);
        surface.ProcessPointer(7, Up, 101, 10);
        Assert.False(editor.Capture);
        Assert.Equal(0, surface.ActivePointerCount);
        surface.ProcessPointer(7, Up, 101, 10);
        Assert.Equal(["down 7 at 100", "click", "up 7 at 101"], events);
        Assert.Equal("zaż", editor.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompositionFinishesBeforeDownEvenWithIndependentPointer(bool nested)
    {
        using var editor = new TextBox();
        using var surface = StartComposition(editor);
        var downs = new List<int>();
        editor.MouseDown += (_, e) =>
        {
            Assert.Equal(-1, surface.GetTextInputState()!.Value.CompositionStart);
            downs.Add(e.PointerId);
        };
        if (nested)
            OnFinish(surface, () => surface.ProcessPointer(8, Down, 100, 10));

        surface.ProcessPointer(7, Down, 10, 10);

        Assert.Equal(nested ? new[] { 8, 7 } : new[] { 7 }, downs);
        Assert.Equal(downs.Count, surface.ActivePointerCount);
        surface.ProcessPointer(7, Up, 10, 10);
        if (nested)
        {
            Assert.Equal(1, surface.ActivePointerCount);
            surface.ProcessPointer(8, Up, 100, 10);
        }
        Assert.False(editor.Capture);
        Assert.Equal(0, surface.ActivePointerCount);
        Assert.Equal("zaż", editor.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompositionCallbackCanRetireTheOriginalRoute(bool dispose)
    {
        using var editor = new TextBox();
        using var surface = StartComposition(editor);
        var downs = 0;
        editor.MouseDown += (_, _) => downs++;
        OnFinish(surface, () =>
        {
            if (dispose) surface.Dispose();
            else editor.Enabled = false;
        });

        surface.ProcessPointer(7, Down, 10, 10);

        Assert.False(editor.Focused);
        Assert.Equal(0, downs);
        Assert.False(editor.Capture);
        Assert.Equal(0, surface.ActivePointerCount);
    }

    [Fact]
    public void DownDuringCancellationPreemptsCompositionCompletion()
    {
        using var editor = new TextBox();
        using var surface = new SkiaControlSurface(editor);
        surface.Resize(200, 40);
        surface.ProcessPointer(7, Down, 10, 10);
        var downs = new List<int>();
        editor.MouseDown += (_, e) => downs.Add(e.X);
        editor.MouseLeave += Replace;

        surface.ProcessPointer(7, Down, 20, 10);

        Assert.Equal([100], downs);
        Assert.Equal(0, surface.GetTextInputState()!.Value.CompositionStart);
        Assert.Equal(1, surface.ActivePointerCount);
        surface.ProcessPointer(7, Up, 100, 10);
        Assert.False(editor.Capture);
        Assert.Equal(0, surface.ActivePointerCount);

        void Replace(object? sender, EventArgs args)
        {
            editor.MouseLeave -= Replace;
            surface.ProcessPointer(7, Down, 100, 10);
            surface.SetComposingText("new");
        }
    }

    private static SkiaControlSurface StartComposition(TextBox editor)
    {
        var surface = new SkiaControlSurface(editor);
        surface.Resize(200, 40);
        editor.Select();
        surface.SetComposingText("zaż");
        Assert.Equal(0, surface.GetTextInputState()!.Value.CompositionStart);
        return surface;
    }

    private static void OnFinish(SkiaControlSurface surface, Action callback)
    {
        surface.Invalidated += Handle;

        void Handle(object? sender, EventArgs args)
        {
            surface.Invalidated -= Handle;
            Assert.Equal(-1, surface.GetTextInputState()!.Value.CompositionStart);
            callback();
        }
    }
}
