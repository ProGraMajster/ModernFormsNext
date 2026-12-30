using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using ModernFormsNext.Accessibility;
using ModernFormsNext.Drawing;
using ModernFormsNext.Diagnostics;
using ModernFormsNext.Rendering.Skia;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class DividerTests
{
    [Fact]
    public void GalleryActionMirrorsOnlyTheStyledHeading()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new ControlGallery.Panels.DividerPanel();
        var window = host.Show(panel, new TestViewport(380, 180, 2.25));
        var heading = Assert.IsType<Divider>(panel.Controls[1]);
        var toggle = Assert.IsType<Button>(Assert.IsType<Divider>(panel.Controls[3]).Content);
        using var before = window.CaptureRenderedSnapshot();
        window.Input.Click(toggle);
        using var after = window.CaptureRenderedSnapshot();
        Assert.Equal(RightToLeft.Yes, heading.RightToLeft);
        Assert.Equal("Restore heading", toggle.Text);
        Assert.Equal(RightToLeft.No, panel.Controls[0].RightToLeft);
        Assert.Contains(Enumerable.Range(50, 620), x => before.GetPixel(x, 139) != after.GetPixel(x, 139));
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(1.25d)]
    [InlineData(1.5d)]
    [InlineData(2.25d)]
    public void NestedOddOriginHasExactlyOneOpaqueDevicePixelOnEitherAxis(double scale)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var panel = root.Controls.Add(new Panel { Bounds = new(3, 5, 130, 130) });
        var rule = panel.Controls.Add(new Divider { Bounds = new(7, 3, 91, 17), RuleBrush = new SolidColorBrush(SKColors.Red) });
        var window = host.Show(root, new TestViewport(150, 150, scale));
        int x = (int)(3 * scale) + (int)(7 * scale), y = (int)(5 * scale) + (int)(3 * scale);
        using (var shot = window.CaptureRenderedSnapshot())
        {
            int row = y + (rule.ScaledHeight - 1) / 2;
            for (int j = y; j < y + rule.ScaledHeight; j++)
                Assert.Equal(j == row, shot.GetPixel(x + 20, j) == SKColors.Red);
        }
        rule.Orientation = Orientation.Vertical;
        rule.Size = new(17, 91);
        using var vertical = window.CaptureRenderedSnapshot();
        for (int i = x; i < x + rule.ScaledWidth; i++)
            Assert.Equal(i == x + (rule.ScaledWidth - 1) / 2, vertical.GetPixel(i, y + 20) == SKColors.Red);
    }

    [Fact]
    public void DashesClipAtInsetsAndBorrowedIconGapMirrors()
    {
        using var host = ModernFormsTestHost.Create();
        using var icon = new SKBitmap(10, 6);
        icon.Erase(SKColors.Blue);
        var brush = new SolidColorBrush(SKColors.Red);
        var rule = new Divider { Inset = 5, Gap = 3, Image = icon, RuleBrush = brush,
            Offset = .25f, DashStyle = DividerDashStyle.Dash };
        var window = host.Show(rule, new TestViewport(100, 20));
        using (var shot = window.CaptureRenderedSnapshot())
        {
            // 80 spare pixels place the icon at 25..34. Ink stops before 22 and restarts at 38.
            for (int i = 0; i < 100; i++)
            {
                var pixel = shot.GetPixel(i, 9);
                Assert.Equal(i is >= 25 and < 35, pixel == SKColors.Blue);
                Assert.Equal((i >= 5 && i < 22 && (i - 5) % 5 < 3) ||
                    (i >= 38 && i < 95 && (i - 38) % 5 < 3), pixel == SKColors.Red);
            }
        }
        rule.RightToLeft = RightToLeft.Yes;
        brush.Color = SKColors.Lime;
        using (var shot = window.CaptureRenderedSnapshot())
        {
            Assert.Equal(SKColors.Blue, shot.GetPixel(65, 9));
            Assert.Equal(SKColors.Lime, shot.GetPixel(5, 9));
        }
        rule.Image = null;
        rule.RuleBrush = new SolidColorBrush(SKColors.Purple);
        rule.DashStyle = DividerDashStyle.Solid;
        brush.Color = SKColors.Yellow;
        using var plain = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Purple, plain.GetPixel(70, 9));
        Assert.Equal(SKColors.Blue, icon.GetPixel(0, 0));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MountedContainersRemeasureWithoutManualLayout(bool table, bool vertical)
    {
        using var host = ModernFormsTestHost.Create();
        var grid = new TableLayoutPanel { ColumnCount = 1, RowCount = 1 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Control parent = table ? grid : new FlowLayoutPanel();
        var rule = parent.Controls.Add(new Divider { AutoSize = true, DesiredLength = 20,
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal });
        var window = host.Show(parent, new TestViewport(480, 350));
        int Span() => vertical ? rule.Height : rule.Width;
        Assert.Equal(20, Span());
        using var first = new Button { Size = new(74, 65) };
        rule.Content = first;
        Assert.Equal(vertical ? 77 : 86, Span());
        Assert.True(window.Input.Focus(first));
        var second = new Button { Size = new(120, 111) };
        rule.Content = second;
        Assert.False(first.Selected);
        Assert.False(first.IsDisposed);
        Assert.Null(first.Parent);
        Assert.Equal(vertical ? 123 : 132, Span());
        second.Visible = false;
        Assert.Equal(20, Span());
        rule.Text = "Network";
        int old = Span();
        rule.Font = new Font(Theme.UIFont.FamilyName, 42);
        Assert.True(Span() > old);
        second.Visible = true;
        Assert.True(window.Input.Focus(second));
        using var other = new Panel();
        other.Controls.Add(second);
        Assert.Null(rule.Content);
        Assert.False(second.Selected);
        Assert.Same(other, second.Parent);
    }

    [Fact]
    public void AccessibleTreeTracksActualVisibleContentAndPointerInput()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var rule = root.Controls.Add(new Divider { Name = "decorative", Bounds = new(8, 8, 200, 50) });
        var window = host.Show(root, new TestViewport(240, 100));
        var tree = root.AccessibilityObject;
        Assert.Equal(0, tree.GetChildCount());
        Assert.False(window.Input.Focus(rule));
        rule.Text = "Settings";
        Assert.Equal(AccessibleControlType.Header, tree.GetChild(0)!.ControlType);
        Assert.Equal("Settings", tree.GetChild(0)!.Name);
        rule.Text = "";
        var action = new Button { Text = "Open" };
        rule.Content = action;
        Assert.Same(action.AccessibilityObject, tree.GetChild(0)!.GetChild(0));
        int clicks = 0;
        action.Click += (_, _) => clicks++;
        window.Input.Click(action);
        Assert.Equal(1, clicks);
        action.Visible = false;
        Assert.Equal(0, tree.GetChildCount());
        rule.AccessibleName = "Network";
        Assert.Equal("Network", tree.GetChild(0)!.Name);
        Assert.Equal(0, tree.GetChild(0)!.GetChildCount());
    }

    [Fact]
    public void CompactCaptionWrapsOrTrimsAndReleasesClippedChild()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var rule = root.Controls.Add(new Divider { Bounds = new(5, 5, 50, 30), Text = "A very long section heading" });
        var window = host.Show(root, new TestViewport(240, 120));
        int single = rule.GetPreferredSize(new(50, 0)).Height;
        using var trimmed = window.CaptureRenderedSnapshot();
        rule.Wrap = true;
        Assert.True(rule.GetPreferredSize(new(50, 0)).Height > single);
        using var wrapped = window.CaptureRenderedSnapshot();
        Assert.Contains(Enumerable.Range(5, 50), x => Enumerable.Range(5, 30).Any(y => trimmed.GetPixel(x,y) != wrapped.GetPixel(x,y)));
        rule.Content = new Button { Size = new(80, 30) };
        rule.Inset = 40;
        rule.Size = new(1, 1);
        Assert.InRange(rule.Content.Width, 0, 1);
        Assert.InRange(rule.Content.Height, 0, 1);
        rule.Size = new(200, 60);
        Assert.Equal(new Size(80, 30), rule.Content.Size);
    }

    [Fact]
    public void CollectionRejectsDuplicatesCyclesAndReentrantReplacementWithoutGhosts()
    {
        using var rule = new Divider();
        using var spare = new Button();
        var original = new Button();
        rule.ControlAdded += (_, _) => rule.Content = spare;
        Assert.Throws<InvalidOperationException>(() => rule.Content = original);
        Assert.Same(original, Assert.Single(rule.Controls));
        Assert.Same(rule, original.Parent);
        Assert.Null(spare.Parent);
        Assert.Throws<InvalidOperationException>(() => rule.Controls.Add(spare));
        Assert.ThrowsAny<ArgumentException>(() => rule.Content = rule);
        Assert.Same(original, rule.Content);
        rule.Dispose();
        Assert.True(original.IsDisposed);
        Assert.False(spare.IsDisposed);
    }

    [Fact]
    public void ReplacementEventsFollowTheSlotAndDisposedChildrenLeaveNoPeer()
    {
        using var divider = new Divider();
        using var first = new Button();
        var second = new Button();
        var order = new List<string>();
        divider.Content = first;
        divider.ControlRemoved += (_, _) => { Assert.Null(divider.Content); order.Add("removed"); };
        divider.ControlAdded += (_, _) => { Assert.Same(second, divider.Content); order.Add("added"); };
        divider.Content = second;
        divider.Content = second;
        Assert.Equal(new[] { "removed", "added" }, order);
        first.Dispose();
        Assert.Same(second, divider.Content);
        second.Dispose();
        Assert.Null(divider.Content);
        Assert.Empty(divider.Controls);
        Assert.Equal(AccessibilityView.Hidden, divider.AccessibilityObject.View);
        Assert.Throws<ObjectDisposedException>(() => divider.Content = first);
    }

    [Theory]
    [InlineData(DividerAlignment.Near, 5, 75)]
    [InlineData(DividerAlignment.Center, 40, 40)]
    [InlineData(DividerAlignment.Far, 75, 5)]
    public void ChildPlacementMirrorsOnlyOnHorizontalAxis(DividerAlignment alignment, int start, int mirrored)
    {
        using var divider = new Divider { Size = new(100, 100), Inset = 5, Alignment = alignment };
        var button = new Button { Size = new(20, 20) };
        divider.Content = button;
        Assert.Equal(new Point(start, 40), button.Location);
        divider.RightToLeft = RightToLeft.Yes;
        Assert.Equal(new Point(mirrored, 40), button.Location);
        divider.Orientation = Orientation.Vertical;
        Assert.Equal(new Point(40, start), button.Location);
    }

    [Fact]
    public void GradientSpansBothSegmentsAndReleasesShadersOnEveryPaint()
    {
        using var host = ModernFormsTestHost.Create();
        using var image = new SKBitmap(10, 8);
        image.Erase(SKColors.Lime);
        var brush = new LinearGradientBrush { End = new(1, 0) };
        brush.GradientStops.Add(new GradientStop(SKColors.Red, 0));
        brush.GradientStops.Add(new GradientStop(SKColors.Blue, 1));
        var divider = new Divider { Image = image, RuleBrush = brush, Offset = .25, Gap = 4, Inset = 5 };
        var window = host.Show(divider, new TestViewport(100, 20));
        using var profiler = PerformanceProfiler.Start();
        for (int frame = 0; frame < 12; frame++)
        {
            bool rtl = frame % 2 != 0;
            divider.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
            divider.Invalidate();
            using var shot = window.CaptureRenderedSnapshot();
            int icon = rtl ? 65 : 25;
            for (int x = 5; x < 95; x++)
            {
                var pixel = shot.GetPixel(x, 9);
                if (x >= icon - 4 && x < icon + 14)
                {
                    if (x >= icon && x < icon + 10) Assert.Equal(SKColors.Lime, pixel);
                    else Assert.Equal(shot.GetPixel(x, 1), pixel);
                    continue;
                }
                // One red-to-blue ramp over 100 pixels, sampled at pixel centers.
                int blue = (int)Math.Round(255 * (x + .5) / 100);
                Assert.InRange(Math.Abs(pixel.Red - (255 - blue)), 0, 1);
                Assert.InRange(Math.Abs(pixel.Blue - blue), 0, 1);
                Assert.Equal(0, pixel.Green);
                Assert.Equal(255, pixel.Alpha);
            }
        }
        var snapshot = profiler.Capture();
        var created = snapshot.UnframedWork.ShadersCreated + snapshot.Frames.Sum(frame => frame.Work.ShadersCreated);
        var disposed = snapshot.UnframedWork.ShadersDisposed + snapshot.Frames.Sum(frame => frame.Work.ShadersDisposed);
        Assert.True(created >= 12);
        Assert.Equal(created, disposed);

        // Inspect the native paint handle as well as the recorder’s shader leases.
        var owned = SkiaBrushPaintFactory.Create(brush, new SKRect(0, 0, 100, 20), SKPaintStyle.Fill);
        Assert.NotNull(owned);
        using (owned) Assert.NotEqual(IntPtr.Zero, owned.Paint.Handle);
        Assert.Equal(IntPtr.Zero, owned.Paint.Handle);
    }

    [Fact]
    public void SharedBrushInvalidatesOnlyLiveSubscribersAndCannotRootAbandonedDivider()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var shared = new SolidColorBrush(SKColors.Red);
        var a = root.Controls.Add(new Divider { RuleBrush = shared });
        var b = root.Controls.Add(new Divider { Top = 30, RuleBrush = shared });
        var window = host.Show(root, new TestViewport(160, 80));
        int first = 0, second = 0;
        a.Invalidated += (_, _) => first++;
        b.Invalidated += (_, _) => second++;
        shared.Color = SKColors.Blue;
        Assert.True(first > 0 && second > 0);
        a.RuleBrush = null;
        first = second = 0;
        shared.Color = SKColors.Lime;
        Assert.Equal(0, first);
        Assert.True(second > 0);
        a.RuleBrush = shared;
        root.Controls.Remove(a);
        a.Dispose();
        var weak = Abandon(shared);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(weak.IsAlive);
        first = second = 0;
        shared.Color = SKColors.Purple;
        Assert.Equal(0, first);
        Assert.True(second > 0);
        using var shot = window.CaptureRenderedSnapshot();
        Assert.Equal(SKColors.Purple, shot.GetPixel(20, 41));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Abandon(SolidColorBrush brush) => new(new Divider { RuleBrush = brush });

    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void ExhaustedSlotRetiresFocusAndRestoresOnlyAuthoredVisibility(Orientation axis)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var action = new Button { Size = new(60, 28), Text = "Apply" };
        var divider = root.Controls.Add(new Divider { Orientation = axis, Size = new(120, 80), Inset = 6, Content = action });
        var window = host.Show(root, new TestViewport(160, 100));
        Assert.True(window.Input.Focus(action));
        divider.Size = axis == Orientation.Horizontal ? new(12, 80) : new(120, 12);
        Assert.False(action.Selected);
        Assert.False(action.CanSelect);
        Assert.False(window.Input.Focus(action));
        Assert.Equal(0, root.AccessibilityObject.GetChildCount());
        divider.Size = new(120, 80);
        Assert.True(action.CanSelect);
        Assert.False(action.Selected);
        Assert.True(window.Input.Focus(action));
        Assert.Same(action.AccessibilityObject, root.AccessibilityObject.GetChild(0)!.GetChild(0));
        divider.Size = new(1, 1);
        action.Visible = false;
        divider.Size = new(120, 80);
        Assert.False(action.Visible);
        Assert.False(action.CanSelect);
        Assert.Equal(0, root.AccessibilityObject.GetChildCount());
    }

    [Fact]
    public void TabSkipsOnlyTheCollapsedSubtreeAndReturnsAfterExpansion()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var before = root.Controls.Add(new Button { Text = "Previous", TabIndex = 0 });
        var middle = new Button { Text = "Middle" };
        var divider = root.Controls.Add(new Divider { Top = 32, Inset = 8, TabIndex = 1, Content = middle });
        var after = root.Controls.Add(new Button { Text = "Next", Top = 66, TabIndex = 2 });
        var window = host.Show(root, new TestViewport(180, 120));
        Assert.True(window.Input.Focus(before));
        window.Input.Tab();
        Assert.True(middle.Selected);
        divider.Width = 16;
        Assert.True(window.Input.Focus(before));
        window.Input.Tab();
        Assert.True(after.Selected);
        divider.Width = 120;
        window.Input.Tab(backwards: true);
        Assert.True(middle.Selected);
    }

    [Fact]
    public void ParentReorderPublishesCommittedCaptionAndChildProjection()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var divider = root.Controls.Add(new Divider());
        host.Show(root, new TestViewport(180, 90));
        var tree = root.AccessibilityObject;
        var states = new List<string>();
        tree.ClientNotification += (_, e) =>
        {
            if (e.EventId != AccessibleEvents.Reorder) return;
            Assert.InRange(tree.GetChildCount(), 0, 1);
            var peer = tree.GetChild(0);
            if (peer != null) Assert.InRange(peer.GetChildCount(), 0, 1);
            states.Add(peer?.GetChild(0)?.Name ?? peer?.Name ?? "empty");
        };
        void Change(Action mutation, string expected)
        {
            states.Clear();
            mutation();
            Assert.NotEmpty(states);
            Assert.Equal(expected, states[^1]);
        }
        Change(() => divider.AccessibleName = "Named", "Named");
        Change(() => divider.AccessibleName = null, "empty");
        Change(() => divider.Text = "Caption", "Caption");
        using var action = new Button { Text = "First" };
        Change(() => divider.Content = action, "First");
        Change(() => action.Visible = false, "Caption");
        Change(() => action.Visible = true, "First");
        Change(() => divider.Content = new Button { Text = "Second" }, "Second");
        var second = divider.Content!;
        Change(() => divider.Content = null, "Caption");
        second.Dispose();
        Change(() => divider.Text = "", "empty");
    }

    [Fact]
    public void DefaultsResetAndInvalidValuesPreserveState()
    {
        using var rule = new Divider { Gap = 9, Thickness = 2, Offset = .5f };
        Assert.Throws<InvalidEnumArgumentException>(() => rule.Alignment = (DividerAlignment)42);
        Assert.Throws<ArgumentOutOfRangeException>(() => rule.Gap = -1);
        foreach (var value in new[] { float.NaN, float.PositiveInfinity, -2f, 65536f })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => rule.Offset = value);
            Assert.Throws<ArgumentOutOfRangeException>(() => rule.Thickness = value);
        }
        Assert.Equal((9, 2d, .5d), (rule.Gap, rule.Thickness, rule.Offset));
        foreach (string name in new[] { "Gap", "Thickness", "Offset" })
            TypeDescriptor.GetProperties(rule)[name]!.ResetValue(rule);
        Assert.Equal((6, 0d, -1d), (rule.Gap, rule.Thickness, rule.Offset));
    }

    [Fact]
    public void BorrowedResourcesOutliveDisposedDividerWithoutRetainingIt()
    {
        using var image = new SKBitmap(8, 8);
        var brush = new SolidColorBrush(SKColors.Red);
        var weak = MakeRule(brush, image);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(weak.IsAlive);
        brush.Color = SKColors.Blue;
        image.Erase(SKColors.Red);
        Assert.Equal(SKColors.Red, image.GetPixel(0, 0));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference MakeRule(SolidColorBrush brush, SKBitmap image)
    {
        using var divider = new Divider { RuleBrush = brush, Image = image };
        return new WeakReference(divider);
    }
}
