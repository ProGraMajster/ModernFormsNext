using System.ComponentModel;
using System.Drawing;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class ConstrainedBoxTests
{
    private sealed class Root : Control
    {
        public override bool Visible { get => true; set { } }
    }

    [Fact]
    public void PreferredSizeUsesIntrinsicBoundsAcrossAlternatingProposals()
    {
        using var box = new ConstrainedBox { AspectRatio = new(16, 9), Padding = new(2),
            Content = new Control { Size = new(160, 90), Margin = new(3) } };
        foreach (int width in new[] { 90, 330, 90, 330 }) {
            box.Size = new(width, 240);
            Assert.Equal(new Size(width == 90 ? 90 : 170, width == 90 ? 55 : 100), box.GetPreferredSize(new(width, 0)));
            Assert.Equal(new Size(90, 55), box.GetPreferredSize(new(0, 55)));
            Assert.Equal(new Size(170, 100), box.PreferredSize);
            Assert.Equal(new Rectangle(5, width == 90 ? 97 : 30, width - 10, width == 90 ? 45 : 180), box.ContentRectangle);
        }
        box.WidthScale = .5;
        box.Size = box.PreferredSize;
        Assert.Equal(new Size(330, 100), box.Size);
        Assert.Equal(new Size(160, 90), box.ContentRectangle.Size);
        Assert.Equal(box.Size, box.PreferredSize);
        box.Content!.Visible = false;
        Assert.Equal(Rectangle.Empty, box.ContentRectangle);
        Assert.Equal(new Size(4, 4), box.PreferredSize);
        box.Content = null;
        Assert.Equal(new Size(4, 4), box.PreferredSize);
    }

    [Fact]
    public void ReparentReplaceAndDisposeUseOneOrdinaryChild()
    {
        using var first = new ConstrainedBox();
        using var second = new ConstrainedBox();
        using var a = first.Controls.Add(new Control());
        var b = new Control();
        first.Controls.Add(a);
        Assert.Single(first.Controls);
        Assert.Throws<InvalidOperationException>(() => first.Controls.Insert(0, b));
        Assert.Throws<InvalidOperationException>(() => second.Controls.AddRange(a, b));
        Assert.Throws<ArgumentException>(() => first.Content = first);
        Assert.Same(a, first.Content);
        second.Content = a;
        Assert.Null(first.Content);
        second.Content = b;
        Assert.Null(a.Parent);
        Assert.False(a.IsDisposed);
        second.Dispose();
        Assert.True(b.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => first.Content = b);
    }

    [Fact]
    public void ReentrantRemovalCannotInsertASecondChild()
    {
        using var source = new Panel();
        using var box = new ConstrainedBox();
        using var moving = source.Controls.Add(new Control());
        var replacement = new Control();
        source.ControlRemoved += (_, _) => box.Content = replacement;
        box.Content = moving;
        Assert.Same(replacement, Assert.Single(box.Controls));
        Assert.Null(moving.Parent);
    }

    [Fact]
    public void LayoutPrecedesBoundsAndDeferredResetDoesNotReassignStableBounds()
    {
        using var box = new ConstrainedBox { Size = new(140, 80), Content = new Control { Margin = Padding.Empty } };
        var child = box.Content!;
        List<string> events = [];
        box.Layout += (_, _) => events.Add("layout");
        child.SizeChanged += (_, _) => events.Add("size");
        box.SuspendLayout();
        box.WidthScale = .5;
        box.HeightScale = .5;
        Assert.Empty(events);
        box.ResumeLayout();
        Assert.Equal(new[] { "layout", "size" }, events);
        Assert.Equal(new Rectangle(35, 20, 70, 40), child.Bounds);
        events.Clear();
        box.ResetConstraints();
        Assert.Equal(new[] { "layout", "size" }, events);
        events.Clear();
        box.PerformLayout();
        Assert.Equal(new[] { "layout" }, events);
    }

    [Fact]
    public void TableFillResizesTheHostAndHonorsIndependentInsets()
    {
        using var root = new Root();
        var table = root.Controls.Add(new TableLayoutPanel { ColumnCount = 1, RowCount = 1 });
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var box = new ConstrainedBox { Dock = DockStyle.Fill, Margin = new(2), Padding = new(3, 4, 5, 6),
            Content = new Control { Margin = new(7, 8, 9, 10), Dock = DockStyle.Fill }, SizeIncrement = new(10, 0),
            ContentAlignment = ContentAlignment.BottomRight };
        table.Controls.Add(box, 0, 0);
        foreach (int width in new[] { 201, 101, 201 }) {
            table.Size = new(width, 104);
            Assert.Equal(new Size(width - 4, 100), box.Size);
            Assert.Equal(new Rectangle(13, 12, width == 201 ? 170 : 70, 72), box.ContentRectangle);
        }
    }

    [Fact]
    public void MinimumMaximumAndUnattainableStepsHaveExplicitPriority()
    {
        using var box = new ConstrainedBox { Size = new(101, 81), AspectRatio = new(16, 9),
            SizeIncrement = new(32, 18), Content = new Control { Margin = Padding.Empty } };
        Assert.Equal(new Rectangle(2, 13, 96, 54), box.ContentRectangle);
        box.SizeIncrement = new(127, 129);
        Assert.Equal(new Size(96, 54), box.ContentRectangle.Size);
        box.MaximumContentSize = new(50, 40);
        box.MinimumContentSize = new(80, 80);
        Assert.Equal(new Size(50, 40), box.ContentRectangle.Size);
        box.Content!.MinimumSize = new(110, 30);
        Assert.Equal(new Rectangle(0, 20, 110, 40), box.ContentRectangle);
        box.Content.MinimumSize = Size.Empty;
        box.ResetConstraints();
        box.Size = Size.Empty;
        Assert.Equal(Size.Empty, box.ContentRectangle.Size);
    }

    [Fact]
    public void ValidationResetAndLargeProductsAreSafe()
    {
        using var box = new ConstrainedBox { Size = new(801, 601), Content = new Control { Margin = Padding.Empty } };
        foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0, -1, 1.001 }) {
            Assert.Throws<ArgumentOutOfRangeException>(() => box.WidthScale = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => box.HeightScale = invalid);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => box.AspectRatio = new(0, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.AspectRatio = new(-2, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.SizeIncrement = new(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.MaximumContentSize = new(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.MinimumContentSize = new(-1, 0));
        Assert.Throws<InvalidEnumArgumentException>(() => box.Rounding = (ConstraintRounding)9);
        Assert.Throws<InvalidEnumArgumentException>(() => box.ContentAlignment = (ContentAlignment)0);
        box.AspectRatio = new(int.MaxValue, int.MaxValue);
        box.SizeIncrement = new(int.MaxValue, int.MaxValue - 1);
        Assert.Equal(new Size(601, 601), box.ContentRectangle.Size);
        box.Content!.Size = new(int.MaxValue - 1, int.MaxValue - 1);
        Assert.Equal(new Size(int.MaxValue - 1, int.MaxValue - 1), box.PreferredSize);
        box.WidthScale = double.Epsilon;
        Assert.Equal(int.MaxValue, box.PreferredSize.Width);
        box.ContentAlignment = ContentAlignment.BottomRight;
        box.ResetConstraints();
        Assert.Equal(new Rectangle(0, 0, 801, 601), box.ContentRectangle);
        foreach (var name in new[] { "WidthScale", "HeightScale", "SizeIncrement", "AspectRatio", "ContentAlignment", "Rounding" })
            Assert.False(TypeDescriptor.GetProperties(box)[name]!.ShouldSerializeValue(box));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MountedAutoSizeReflowsSiblingWithoutConsumerLayout(bool useTable)
    {
        using var root = new Root { Size = new(1600, 600) };
        Panel parent;
        if (useTable) {
            var table = new TableLayoutPanel { ColumnCount = 2, RowCount = 1 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            parent = table;
        }
        else parent = new FlowLayoutPanel();
        root.Controls.Add(parent);
        parent.Size = new(1500, 450);
        using var button = new Button { AutoSize = true, Size = new(80, 40), Margin = Padding.Empty, Text = "Go" };
        var box = parent.Controls.Add(new ConstrainedBox { AutoSize = true, Margin = Padding.Empty, Content = button });
        var sibling = parent.Controls.Add(new Control { Size = new(20, 20), Margin = Padding.Empty });
        int passes = 0;
        parent.Layout += (_, _) => passes++;
        void Check(int width, int height)
        {
            Assert.Equal(new Size(width, height), box.Size);
            Assert.Equal(width, sibling.Left);
            Assert.InRange(passes, 0, 6);
            passes = 0;
            for (int i = 0; i < 3; i++) {
                Assert.Equal(box.Size, box.PreferredSize);
                Assert.Equal(width + 20, parent.PreferredSize.Width);
            }
            Assert.Equal(0, passes);
        }

        Check(80, 40);
        button.Text = "Button retains its specified size";
        Check(80, 40);
        button.Size = new(108, 47);
        Check(108, 47);
        box.AspectRatio = new(1, 1);
        Check(108, 108);
        box.WidthScale = .5;
        Check(216, 108);
        box.SizeIncrement = new(20, 20);
        Check(200, 100);
        button.Margin = new(2);
        Check(204, 104);
        box.Padding = new(4);
        Check(212, 112);
        button.Hide();
        Check(8, 8);
        button.Show();
        Check(212, 112);
        box.ResetConstraints();
        Check(120, 59);
        using var label = new Label { Margin = Padding.Empty, AutoSize = true, Size = new(88, 38), Text = "A" };
        box.Content = label;
        label.Text = "A longer label";
        Check(96, 46);
        var group = new GroupBox { AutoSize = true, Margin = Padding.Empty, Text = "A" };
        box.Content = group;
        var small = group.PreferredSize;
        Check(small.Width + 8, small.Height + 8);
        group.Text = "A longer caption";
        var large = group.PreferredSize;
        Assert.True(large.Width > small.Width);
        Check(large.Width + 8, large.Height + 8);
        group.Text = "A";
        Check(small.Width + 8, small.Height + 8);
    }

    [Fact]
    public void OnePixelTableCellStillLimitsArrangement()
    {
        using var root = new Root();
        var table = root.Controls.Add(new TableLayoutPanel { Size = new(200, 80), ColumnCount = 2, RowCount = 1 });
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var box = new ConstrainedBox { AutoSize = true, Margin = Padding.Empty,
            Content = new Control { Size = new(80, 40), Margin = Padding.Empty } };
        table.Controls.Add(box, 0, 0);
        Assert.Equal(1, box.Width);
        Assert.Equal(new Size(1, 40), box.ContentRectangle.Size);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovalCallbackRetainsNewerOwnershipOrDisposesDestination(bool dispose)
    {
        using var box = new ConstrainedBox();
        using var other = new Panel();
        using var old = box.Controls.Add(new Button());
        using var incoming = new Button();
        box.ControlRemoved += (_, _) => {
            if (dispose) box.Dispose();
            else other.Controls.Add(incoming);
        };
        box.Content = incoming;
        Assert.Empty(box.Controls);
        Assert.Same(dispose ? null : other, incoming.Parent);
        Assert.False(incoming.IsDisposed);
    }

    [Theory]
    [InlineData(29, 100, 29)]
    [InlineData(29, 100, 1)]
    [InlineData(57, 100, 19)]
    [InlineData(58, 100, 2)]
    [InlineData(145, 1000, 5)]
    [InlineData(69, 100, 23)]
    public void DecimalScalePreservesMeasuredGridWithoutGrowingSmallerSlots(int pixels, int slot, int step)
    {
        double scale = (double)pixels / slot;
        using var box = new ConstrainedBox { WidthScale = scale, HeightScale = scale, SizeIncrement = new(step, step),
            Content = new Control { Size = new(pixels, pixels), Margin = Padding.Empty } };
        box.Size = box.PreferredSize;
        Assert.Equal(new Size(slot, slot), box.Size);
        Assert.Equal(new Size(pixels, pixels), box.ContentRectangle.Size);
        box.Size = new(slot - 1, slot - 1);
        int smaller = (slot - 1) * pixels / (slot * step) * step;
        Assert.Equal(new Size(smaller, smaller), box.ContentRectangle.Size);
        box.Size = new(slot, slot);
        box.WidthScale = Math.BitDecrement(scale);
        Assert.Equal(pixels - step, box.ContentRectangle.Width);
        Assert.Equal(pixels, box.ContentRectangle.Height);
        box.WidthScale = scale;
        box.AspectRatio = new(1, 1);
        Assert.Equal(new Size(pixels, pixels), box.ContentRectangle.Size);
    }

    [Fact]
    public void DecimalGridDistinguishesExactUpAndNearestHalfSteps()
    {
        using var box = new ConstrainedBox { WidthScale = .07, HeightScale = .285, Size = new(100, 100),
            Rounding = ConstraintRounding.Up, Content = new Control { Margin = Padding.Empty } };
        Assert.Equal(7, box.ContentRectangle.Width);
        box.WidthScale = Math.BitIncrement(.07);
        Assert.Equal(8, box.ContentRectangle.Width);
        box.Rounding = ConstraintRounding.Nearest;
        Assert.Equal(29, box.ContentRectangle.Height);
        box.Height = 99;
        Assert.Equal(28, box.ContentRectangle.Height);
    }

    [Fact]
    public void IntegerEnumerationMatchesJointGridAndIndependentRounding()
    {
        using var box = new ConstrainedBox { Content = new Control { Margin = Padding.Empty } };
        var rng = new Random(801);
        for (int i = 0; i < 600; i++) {
            int w = rng.Next(8, 75), h = rng.Next(8, 75), x = rng.Next(1, 6), y = rng.Next(1, 6);
            int sx = rng.Next(1, 10), sy = rng.Next(1, 10), fx = rng.Next(1, 9), fy = rng.Next(1, 9);
            int minW = rng.Next(0, 8), minH = rng.Next(0, 8);
            int maxW = rng.Next(8, w + 1), maxH = rng.Next(8, h + 1);
            box.Size = new(w, h);
            box.MinimumContentSize = new(minW, minH);
            box.MaximumContentSize = new(maxW, maxH);
            box.WidthScale = fx / 8d;
            box.HeightScale = fy / 8d;
            box.AspectRatio = i % 3 == 0 ? Size.Empty : new(x, y);
            box.SizeIncrement = new(sx, sy);
            box.Rounding = (ConstraintRounding)(i % 3 == 0 ? i / 3 % 3 : i / 2 % 3);

            // Exhaustive lattice search with rational comparisons. No ratio reduction or LCM.
            var widths = Enumerable.Range(minW, maxW - minW + 1).ToArray();
            var heights = Enumerable.Range(minH, maxH - minH + 1).ToArray();
            var pairs = (from a in widths from b in heights where a * y == b * x select new Size(a, b)).ToArray();
            int Choose(int[] values, int numerator, int denominator)
            {
                int below = values.LastOrDefault(v => v * denominator <= numerator, values.First());
                int above = values.FirstOrDefault(v => v * denominator >= numerator, values.Last());
                return box.Rounding switch {
                    ConstraintRounding.Down => below,
                    ConstraintRounding.Up => above,
                    _ => (above + below) * denominator <= 2 * numerator ? above : below
                };
            }
            int Axis(int[] values, int step, int target)
            {
                int[] grid = values.Where(v => v % step == 0).ToArray();
                return Choose(grid.Any(v => v > 0) ? grid : values, target, 8);
            }
            Size expected;
            if (!box.AspectRatio.IsEmpty && pairs.Any(s => s.Width > 0)) {
                var grid = pairs.Where(s => s.Width % sx == 0 && s.Height % sy == 0).ToArray();
                var candidates = grid.Any(s => s.Width > 0) ? grid : pairs;
                int chosen = Choose(candidates.Select(s => s.Width).ToArray(), Math.Min(w * fx * y, h * fy * x), 8 * y);
                expected = candidates.Single(s => s.Width == chosen);
            }
            else expected = new(Axis(widths, sx, w * fx), Axis(heights, sy, h * fy));
            Assert.Equal(expected, box.ContentRectangle.Size);
        }
    }

    [Theory]
    [InlineData(RightToLeft.No)]
    [InlineData(RightToLeft.Yes)]
    public void TableResizeAndFlowReflowPreserveIntrinsicChild(RightToLeft direction)
    {
        using var root = new Root { Size = new(500, 400), RightToLeft = direction };
        var table = root.Controls.Add(new TableLayoutPanel { ColumnCount = 1, RowCount = 1 });
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        table.Controls.Add(flow, 0, 0);
        var first = flow.Controls.Add(new Control { Size = new(100, 50), Margin = Padding.Empty });
        var box = flow.Controls.Add(new ConstrainedBox { AutoSize = true, AspectRatio = new(1, 1), Margin = Padding.Empty,
            Content = new Control { Size = new(80, 40), Margin = Padding.Empty } });
        foreach (int width in new[] { 150, 300, 150, 300 }) {
            table.Size = new(width, 250);
            table.PerformLayout();
            flow.PerformLayout();
            Assert.Equal(width, flow.Width);
            Assert.Equal(width == 150, box.Top > first.Top);
            Assert.Equal(new Size(80, 80), box.Size);
            Assert.Equal(new Rectangle(0, 0, 80, 80), box.ContentRectangle);
            int changes = 0;
            box.Content!.SizeChanged += (_, _) => changes++;
            for (int i = 0; i < 4; i++) {
                Assert.Equal(new Size(40, 40), box.GetPreferredSize(new(40, 0)));
                Assert.Equal(new Size(80, 80), box.GetPreferredSize(new(0, 130)));
                flow.PerformLayout();
                table.PerformLayout();
            }
            Assert.Equal(0, changes);
        }
    }
}
