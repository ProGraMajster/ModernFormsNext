using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class RulerGestureTests
{
    [Fact]
    public void RoutedUnrelatedUpAndCancelDoNotReleaseTheOwner()
    {
        using var ruler = new Ruler { Editable = true, Width = 160, Height = 48 };
        using var surface = new SkiaControlSurface(ruler);
        surface.Resize(160, 48);
        MouseEventArgs Contact(int id, int x) =>
            new(MouseButtons.Left, 1, x, 20, default, null, null, Keys.None, id, PointerDeviceKind.Touch);
        Assert.True(ruler.RaiseMouseDown(Contact(11, 30)));
        ruler.RaiseMouseUp(Contact(12, 90));
        ruler.CancelPointerInteraction(13);
        Assert.True(ruler.Capture);
        ruler.RaiseMouseMove(Contact(12, 80));
        Assert.Equal(30, ruler.Value);
        ruler.RaiseMouseMove(Contact(11, 60));
        Assert.Equal(60, ruler.Value);
        ruler.CancelPointerInteraction();
        Assert.False(ruler.Capture);
        ruler.RaiseMouseMove(Contact(11, 80));
        Assert.Equal(60, ruler.Value);
    }

    [Theory]
    [InlineData(ControlSurfacePointerAction.Cancel)]
    [InlineData(ControlSurfacePointerAction.Up)]
    public void OnlyFirstContactControlsScaleUntilItEnds(ControlSurfacePointerAction release)
    {
        using var ruler = new Ruler { Editable = true, FixedCursor = true, Value = 50 };
        using var surface = new SkiaControlSurface(ruler);
        surface.Resize(180, 48);
        void Send(int id, ControlSurfacePointerAction action, int x) => surface.ProcessPointer(id, action, x, 20);
        Send(1, ControlSurfacePointerAction.Down, 60);
        Send(2, ControlSurfacePointerAction.Down, 120);
        Send(2, ControlSurfacePointerAction.Move, 100);
        Send(2, release, 100);
        Assert.Equal(50, ruler.Value);
        Assert.True(ruler.Capture);
        Send(1, ControlSurfacePointerAction.Move, 40);
        Assert.Equal(70, ruler.Value);
        Send(3, ControlSurfacePointerAction.Down, 50);
        Send(1, release, 40);
        Assert.False(ruler.Capture);
        Send(3, ControlSurfacePointerAction.Move, 120);
        Send(3, release, 120);
        Assert.Equal(70, ruler.Value);
        Send(4, ControlSurfacePointerAction.Down, 60);
        Send(4, ControlSurfacePointerAction.Move, 50);
        Assert.Equal(80, ruler.Value);
        surface.ProcessPointer(ControlSurfacePointerAction.Cancel, 0, 0);
        Assert.False(ruler.Capture);
        Assert.Equal(0, surface.ActivePointerCount);
    }

    [Fact]
    public void ChangingProjectionCancelsDragInsteadOfReusingOldAnchor()
    {
        foreach (Action<Ruler> change in new Action<Ruler>[] {
            r => r.Zoom = 2, r => r.Mirrored = true, r => r.Maximum = 150, r => r.FixedCursor = false,
            r => r.Orientation = Orientation.Vertical, r => r.Offset = 8, r => r.Padding = new(5),
            r => r.Style.Border.Left.Width = 3, r => r.MinorInterval = 3 })
        {
            using var ruler = new Ruler { Editable = true, FixedCursor = true, Value = 50 };
            using var surface = new SkiaControlSurface(ruler);
            surface.Resize(180, 48);
            surface.ProcessPointer(1, ControlSurfacePointerAction.Down, 60, 20);
            surface.ProcessPointer(1, ControlSurfacePointerAction.Move, 50, 20);
            Assert.Equal(60, ruler.Value);
            change(ruler);
            surface.ProcessPointer(1, ControlSurfacePointerAction.Move, 30, 10);
            Assert.Equal(60, ruler.Value);
            Assert.False(ruler.Capture);
        }
    }

    [Fact]
    public void SingularRangeRetiresFocusAndPublishesReadOnlyState()
    {
        using var panel = new Panel();
        var ruler = panel.Controls.Add(new Ruler { Editable = true });
        var next = panel.Controls.Add(new Button { Top = 80 });
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(240, 150);
        var peer = ruler.AccessibilityObject;
        var events = new List<AccessibleEvents>();
        peer.ClientNotification += (_, e) => events.Add(e.EventId);
        ruler.Select();
        Assert.True(ruler.Selected);
        ruler.SetRange(0, 0);
        Assert.False(ruler.TabStop);
        Assert.False(ruler.CanSelect);
        Assert.False(ruler.Selected);
        Assert.True(peer.RangeValue!.Value.IsReadOnly);
        Assert.True(peer.State.HasFlag(AccessibleStates.ReadOnly));
        Assert.False(peer.SupportedActions.HasFlag(AccessibleActions.SetValue));
        Assert.Contains(AccessibleEvents.RangeValueChanged, events);
        Assert.Contains(AccessibleEvents.StateChange, events);
        surface.ProcessKeyDown(Keys.Tab);
        surface.ProcessKeyUp(Keys.Tab);
        Assert.True(next.Selected);
        events.Clear();
        ruler.Maximum = 20;
        Assert.True(ruler.TabStop && ruler.CanSelect);
        Assert.False(peer.RangeValue!.Value.IsReadOnly);
        Assert.Contains(AccessibleEvents.StateChange, events);
        Assert.Contains(AccessibleEvents.RangeValueChanged, events);
        ruler.Select();
        Assert.True(ruler.Selected);
        events.Clear();
        ruler.Enabled = false;
        Assert.False(ruler.Selected);
        Assert.True(peer.RangeValue!.Value.IsReadOnly);
        Assert.Contains(AccessibleEvents.RangeValueChanged, events);
        surface.ProcessKeyDown(Keys.Tab);
        surface.ProcessKeyUp(Keys.Tab);
        Assert.True(next.Selected);
        ruler.Enabled = true;
        ruler.Editable = false;
        ruler.SetRange(1, 1);
        ruler.Editable = true;
        Assert.False(ruler.TabStop || ruler.CanSelect);
    }
}
