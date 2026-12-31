using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Diagnostics;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class PieMenuTests
{
    private static readonly Point Center = new(140, 140), East = new(210, 140), South = new(140, 210);

    [Fact]
    public void WeightedHalfRingUsesKnownCompassBoundariesAndExcludesTheOuterEdge()
    {
        using var menu = new PieMenu { StartAngle = -360, SweepAngle = 180, GapAngle = 0 };
        menu.Items.Add(new PieMenuItem { Weight = 1 });
        menu.Items.Add(new PieMenuItem { Weight = 0 });
        menu.Items.Add(new PieMenuItem { Weight = 3 });
        var sectors = PieMenu.Divide(menu.Items, 180, 0);
        Assert.Equal(new PieMenu.Sector(0, 45), sectors[0]);
        Assert.Equal(default, sectors[1]);
        Assert.Equal(new PieMenu.Sector(45, 180), sectors[2]);
        var ring = new PieMenu.RingLayout(280, 320, Center, 28, 120, false, false, 40, 7, 0, 280);
        int At(int x, int y) => ring.Hit(new(140 + x, 140 + y), sectors, 0, 3);
        Assert.Equal(-1, At(27, 0));
        Assert.Equal(0, At(28, 0));
        Assert.Equal(0, At(119, 0));
        Assert.Equal(-1, At(120, 0));
        Assert.Equal(0, At(50, 49));
        Assert.Equal(2, At(50, 50));
        Assert.Equal(2, At(0, 60));
        Assert.Equal(-1, At(-60, 0));
        Assert.Equal(-1, At(50, -1));
        Assert.Equal(0, (ring with { Rtl = true }).Hit(new(70, 140), sectors, 0, 3));
        var gapped = PieMenu.Divide(menu.Items, 180, 10);
        Assert.Equal(new PieMenu.Sector(5, 45), gapped[0]);
        Assert.Equal(new PieMenu.Sector(55, 175), gapped[2]);
        Assert.Equal(-1, ring.Hit(new(190, 190), gapped, 0, 3, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => menu.StartAngle = double.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => menu.SweepAngle = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => menu.GapAngle = -1);
        foreach (double value in new[] { -1, double.NaN, double.PositiveInfinity, 1_000_001 })
            Assert.Throws<ArgumentOutOfRangeException>(() => ((PieMenuItem)menu.Items[0]).Weight = value);
    }

    [Fact]
    public void MouseDragHoldsPreviewAcrossSeamButRejectsCenterOutsideAndLostCapture()
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { StartAngle = 720, GapAngle = 0 };
        var calls = new List<string>();
        foreach (string name in new[] { "SE", "SW", "NW", "NE" })
            menu.Items.Add(name, onClick: (_, _) => calls.Add(name));
        host.Show(menu, 280, 320);
        var first = menu.AccessibilityObject.GetChild(0)!;
        Assert.Equal("SW", first.Navigate(AccessibleNavigation.Next)!.Name);
        Assert.Same(first, first.Navigate(AccessibleNavigation.Next)!.Navigate(AccessibleNavigation.Previous));
        host.Input.PointerDown(Center);
        host.Input.Move(new Point(210, 135));
        Assert.Same(menu.Items[3], menu.PreviewItem);
        host.Input.Move(new Point(210, 141));
        Assert.Same(menu.Items[3], menu.PreviewItem);
        host.Input.Move(new Point(210, 150));
        Assert.Same(menu.Items[0], menu.PreviewItem);
        host.Input.PointerUp(Center);
        host.Input.PointerDown(East);
        host.Input.PointerUp(new Point(260, 140));
        host.Input.PointerDown(East);
        host.Input.LoseCapture();
        host.Input.PointerUp(East);
        host.Input.Click(East, MouseButtons.Right);
        Assert.Empty(calls);
        host.Input.PointerDown(Center);
        host.Input.Move(South);
        Assert.Empty(calls);
        host.Input.PointerUp(South);
        Assert.Equal(["SW"], calls);
        Assert.False(menu.Capture);
    }

    [Fact]
    public void TouchOwnerSurvivesSecondaryReleaseAndNestedBackReturnsFocus()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var origin = root.Controls.Add(new Button { Left = 300 });
        var menu = root.Controls.Add(new PieMenu { GapAngle = 0 });
        int count = 0;
        var group = menu.Items.Add("Tools");
        group.Items.Add("Ink", onClick: (_, _) => count++);
        host.Show(root, 420, 330);
        host.Input.Focus(origin);
        menu.Open(Center);
        host.Input.Touch(7, ControlSurfacePointerAction.Down, East);
        host.Input.Touch(8, ControlSurfacePointerAction.Down, South);
        host.Input.Touch(8, ControlSurfacePointerAction.Up, South);
        Assert.True(menu.Capture);
        Assert.Same(group, menu.PreviewItem);
        host.Input.Touch(7, ControlSurfacePointerAction.Up, East);
        Assert.Equal("Ink", menu.AccessibilityObject.GetChild(0)!.Name);
        host.Input.PressKey(Keys.Escape);
        Assert.Same(group, menu.PreviewItem);
        host.Input.PressKey(Keys.Enter);
        host.Input.Touch(9, ControlSurfacePointerAction.Down, South);
        host.Input.Touch(9, ControlSurfacePointerAction.Cancel, South);
        Assert.False(menu.Capture);
        Assert.Equal(0, count);
        host.Input.PressKey(Keys.Home);
        host.Input.PressKey(Keys.Enter);
        Assert.Equal(1, count);
        Assert.Same(origin, host.FocusedControl);
    }

    [Fact]
    public void PressKeepsClampedCenterDespiteExpansionAndPenReleaseRunsOnce()
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { StartAngle = 0, GapAngle = 0 };
        var calls = new List<string>();
        foreach (string name in new[] { "SE", "SW", "NW", "NE" })
            menu.Items.Add(name, onClick: (_, _) => calls.Add(name));
        host.Show(new Panel { Controls = { menu } }, 600, 600);
        menu.Open(new Point(580, 580));
        MouseEventArgs Pen() => new(MouseButtons.Left, 1, 220, 220, Point.Empty, null, null, Keys.None, 27, PointerDeviceKind.Pen);
        Assert.True(menu.RaiseMouseDown(Pen()));
        Assert.Equal("SE", menu.PreviewItem!.Text);
        menu.Size = new Size(540, 540);
        menu.RaiseMouseMove(Pen());
        Assert.Equal("SE", menu.PreviewItem!.Text);
        menu.RaiseMouseUp(Pen());
        menu.RaiseMouseUp(Pen());
        Assert.Equal(["SE"], calls);
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("close")]
    [InlineData("dispose")]
    [InlineData("replace")]
    [InlineData("reopen")]
    [InlineData("disable")]
    [InlineData("query")]
    public void StaleClickNeverDispatchesACommand(string change)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { GapAngle = 0 };
        var item = menu.Items.Add("Paint");
        int clicks = 0, commands = 0;
        item.Command = new DelegateCommand(_ => commands++, _ =>
        {
            if (change == "query" && clicks > 0) menu.Open(Center);
            return true;
        });
        item.Click += (_, _) =>
        {
            clicks++;
            switch (change)
            {
                case "remove": menu.Items.Clear(); break;
                case "close": menu.Close(); break;
                case "dispose": menu.Dispose(); break;
                case "replace": item.Command = new DelegateCommand(_ => commands++); break;
                case "reopen": menu.Open(Center); break;
                case "disable": item.Enabled = false; break;
            }
        };
        host.Show(new Panel { Controls = { menu } }, 280, 320);
        host.Input.Click(East);
        Assert.Equal((1, 0), (clicks, commands));
        if (change is "reopen" or "query") Assert.True(menu.Visible);
        item.Dispose();
    }

    [Fact]
    public void TinyRtlListPagesEveryLeafIncludingZeroWeightAndRejectsStalePeers()
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { ListMode = true, RightToLeft = RightToLeft.Yes };
        menu.Style.FontSize = 32;
        var calls = new List<int>();
        foreach (int n in Enumerable.Range(0, 70))
        {
            var item = menu.Items.Add(new PieMenuItem { Weight = 0, Text = n.ToString() });
            item.Click += (_, _) => calls.Add(n);
        }
        host.Show(menu, 120, 72);
        var old = menu.AccessibilityObject.GetChild(0)!;
        for (int i = 0; i < 70; i++)
        {
            menu.Open(Center);
            host.Input.PressKey(Keys.Home);
            for (int j = 0; j < i; j++) host.Input.PressKey(Keys.Down);
            var peer = menu.AccessibilityObject.GetChild(0)!;
            Assert.Equal(i.ToString(), peer.Name);
            Assert.False(peer.Bounds.IsEmpty);
            Assert.True(peer.PerformAction(AccessibleActions.Invoke));
            Assert.False(old.PerformAction(AccessibleActions.Invoke));
        }
        Assert.Equal(Enumerable.Range(0, 70), calls);
    }

    [Fact]
    public void RoutedActionHonorsCancellationAvailabilityAndOrderAcrossInputPaths()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var command = new RoutedCommand("Tool");
        var log = new List<string>();
        bool allowed = false, cancel = true;
        root.CommandBindings.Add(new(command, (_, e) => { log.Add("route"); e.Handled = true; },
            (_, e) => e.CanExecute = allowed));
        var menu = root.Controls.Add(new PieMenu { GapAngle = 0 });
        var item = menu.Items.Add("Brush", onClick: (_, _) => log.Add("click"));
        item.Command = command;
        menu.Selecting += (_, e) =>
        {
            Assert.Same(item, e.Item);
            log.Add("select");
            e.Cancel = cancel;
        };
        host.Show(root, 300, 340);
        host.Input.Click(East);
        Assert.Empty(log);
        Assert.False(item.Enabled);
        allowed = true;
        command.RaiseCanExecuteChanged();
        Assert.True(item.Enabled);
        host.Input.Click(East);
        Assert.Equal(["select"], log);
        Assert.True(menu.Visible);
        cancel = false;
        Assert.True(menu.AccessibilityObject.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(["select", "select", "click", "route"], log);
        Assert.False(menu.Visible);
    }

    [Fact]
    public void ThrowingOrReopeningCommandCannotReenterOrCloseANewSession()
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu();
        var item = menu.Items.Add("Tool");
        int calls = 0;
        item.Command = new DelegateCommand(_ =>
        {
            calls++;
            menu.Open(Center);
            Assert.False(menu.AccessibilityObject.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
            if (calls == 1) throw new InvalidOperationException("command");
        });
        host.Show(menu, 280, 320);
        Assert.Throws<InvalidOperationException>(() => menu.AccessibilityObject.GetChild(0)!.PerformAction(AccessibleActions.Invoke));
        Assert.True(menu.Visible);
        host.Input.Click(East);
        Assert.True(menu.Visible);
        Assert.False(menu.Capture);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void ExactFullRingAndGappedArcMatchIndependentCompassSamples()
    {
        using var menu = new PieMenu();
        for (int i = 0; i < 4; i++) menu.Items.Add(i.ToString());
        var ring = new PieMenu.RingLayout(280, 320, Center, 28, 120, false, false, 40, 7, 0, 280);
        var sectors = PieMenu.Divide(menu.Items, 360, 0);
        var arc = PieMenu.Divide(menu.Items, 180, 10);
        // Independent integer compass table. Four 35 degree wedges centered at
        // 22.5 + 45n in a semicircle with 5 degrees removed at either end.
        for (int degrees = 0; degrees < 360; degrees++)
        {
            double angle = degrees * Math.PI / 180;
            int x = (int)Math.Round(Math.Cos(angle) * 110);
            int y = (int)Math.Round(Math.Sin(angle) * 110);
            var point = new Point(140 + x, 140 + y);
            Assert.Equal(degrees / 90, ring.Hit(point, sectors, 0, 4));
            Assert.Equal(degrees / 90, (ring with { Rtl = true }).Hit(new(140 - x, 140 + y), sectors, 0, 4));
            // Integer rasterization can move an intended exact non-cardinal boundary.
            if (degrees % 45 is 5 or 40) continue;
            int expected = degrees < 180 && degrees % 45 is > 5 and < 40 ? degrees / 45 : -1;
            Assert.Equal(expected, ring.Hit(point, arc, 0, 4));
        }
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(2.25d)]
    public void ReplacingHeldItemAndReleasingOverDisabledNeighborNeverCommits(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { StartAngle = 0, GapAngle = 0 };
        int calls = 0;
        var first = menu.Items.Add("Lower", onClick: (_, _) => calls++);
        menu.Items.Add("Upper", onClick: (_, _) => calls++).Enabled = false;
        host.Show(menu, new TestViewport(280, 320, scale));
        host.Input.PointerDown(new Point(220, 141));
        Assert.Same(first, menu.PreviewItem);
        host.Input.PointerUp(new Point(220, 139));
        Assert.Equal(0, calls);
        host.Input.PointerDown(South);
        menu.Items[0] = new MenuItem("Replacement", onClick: (_, _) => calls++);
        host.Input.PointerUp(South);
        Assert.Equal(0, calls);
        Assert.False(menu.Capture);
        host.Input.Click(South);
        Assert.Equal(1, calls);
        first.Dispose();
    }

    [Fact]
    public void TouchPagesSingleRowListAndEntersAndLeavesNestedCommands()
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { ListMode = true, RightToLeft = RightToLeft.Yes };
        menu.Style.FontSize = 30;
        menu.Items.Add("First");
        var branch = menu.Items.Add("Second");
        int clicks = 0;
        branch.Items.Add("Child", onClick: (_, _) => clicks++);
        host.Show(menu, 160, 80);
        void Tap(int x, int y)
        {
            host.Input.Touch(4, ControlSurfacePointerAction.Down, new(x, y));
            host.Input.Touch(4, ControlSurfacePointerAction.Up, new(x, y));
        }
        Tap(60, 60);
        Assert.Equal("Second", menu.AccessibilityObject.GetChild(0)!.Name);
        Tap(80, 20);
        Assert.Equal("Child", menu.AccessibilityObject.GetChild(0)!.Name);
        Tap(20, 60);
        Assert.Equal("Second", menu.AccessibilityObject.GetChild(0)!.Name);
        Assert.Equal(0, clicks);
        Tap(80, 20);
        Tap(80, 20);
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void InsertionInvalidatesPressBeforeTheNewCommandQueriesItsOwner()
    {
        using var host = ModernFormsTestHost.Create();
        var menu = new PieMenu { StartAngle = 0, GapAngle = 0 };
        int calls = 0;
        menu.Items.Add("Lower", onClick: (_, _) => calls++);
        menu.Items.Add("Upper", onClick: (_, _) => calls++);
        host.Show(menu, 280, 320);
        host.Input.PointerDown(new Point(140, 70));
        Assert.Equal("Upper", menu.PreviewItem!.Text);
        int queries = 0;
        var inserted = new MenuItem("New")
        {
            Command = new DelegateCommand(_ => calls++, _ =>
            {
                if (++queries == 1) host.Input.PointerUp(new Point(140, 70));
                return true;
            })
        };
        menu.Items.Insert(0, inserted);
        Assert.True(queries > 0);
        Assert.Equal(0, calls);
        Assert.Null(menu.PreviewItem);
        Assert.False(menu.Capture);
    }

    [Fact]
    public void RenderingIsBoundedByOnePageAndBorrowedImageSurvivesDisposal()
    {
        using var image = new SKBitmap(16, 16);
        image.Erase(SKColors.Red);
        using var output = new SKBitmap(280, 320);
        using var canvas = new SKCanvas(output);
        using (var menu = new PieMenu { GapAngle = 0 })
        using (var surface = new SkiaControlSurface(menu))
        {
            var item = menu.Items.Add("Paint", image);
            item.Checked = true;
            surface.Resize(280, 320);
            surface.Render(canvas);
            var baseline = output.GetPixel(190, 170);
            surface.ProcessPointer(11, ControlSurfacePointerAction.Down, 210, 140);
            surface.Render(canvas);
            Assert.NotEqual(baseline, output.GetPixel(190, 170));
            Assert.True(menu.AccessibilityObject.GetChild(0)!.State.HasFlag(AccessibleStates.Checked));
            for (int i = 0; i < 1000; i++) menu.Items.Add("Tool");
            surface.Render(canvas);
            Assert.InRange(menu.AccessibilityObject.GetChildCount(), 5, 11);
            using var profiler = PerformanceProfiler.Start(new() { DetailedControls = true, TrackAllocations = true });
            for (int frame = 0; frame < 8; frame++)
            {
                menu.Invalidate();
                surface.Render(canvas);
            }
            var frames = profiler.Capture().Frames;
            Assert.Equal(8, frames.Count);
            Assert.All(frames, frame =>
            {
                Assert.True(frame.Completed);
                Assert.Equal(0, frame.Work.SurfaceAllocations);
                Assert.Equal(0, frame.Work.LayoutPasses);
                Assert.InRange(frame.Work.ControlsRepainted, 1, 2);
                Assert.NotNull(frame.AllocatedBytes);
            });
            Assert.False(menu.Capture);
        }
        Assert.Equal(SKColors.Red, image.GetPixel(0, 0));
    }
}
