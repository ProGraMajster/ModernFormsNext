using System.Drawing;
using ModernFormsNext.Layout;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class LayoutPanelLifetimeTests
{
    [Theory]
    [InlineData(false, false, "hide")]
    [InlineData(false, false, "move")]
    [InlineData(false, false, "dispose")]
    [InlineData(false, true, "hide")]
    [InlineData(false, true, "move")]
    [InlineData(false, true, "dispose")]
    [InlineData(true, false, "hide")]
    [InlineData(true, false, "move")]
    [InlineData(true, false, "dispose")]
    [InlineData(true, true, "hide")]
    [InlineData(true, true, "move")]
    [InlineData(true, true, "dispose")]
    public void LayoutPanelRetriesRetiredSiblingAfterChildMeasurement(bool custom, bool measure, string change)
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var destination = root.Controls.Add(new Panel { Left = 250 });
        var panel = root.Controls.Add(new LayoutPanel { Spacing = 5 });
        var first = panel.Controls.Add(new Probe { AutoSize = true });
        var second = panel.Controls.Add(new Probe { AutoSize = true });
        var last = panel.Controls.Add(new Probe { AutoSize = true });
        if (custom) panel.Strategy = new ExternalStack();
        host.Show(root, 480, 200);
        Assert.Equal(50, last.Top);
        var old = second.Bounds;
        int calls = first.Calls;
        int secondCalls = second.Calls;
        first.Once = () => {
            if (change == "hide") second.Visible = false;
            else if (change == "move") destination.Controls.Add(second);
            else second.Dispose();
        };

        if (measure) Assert.Equal(new Size(40, 45), panel.GetPreferredSize(Size.Empty));
        else panel.PerformLayout();

        Assert.InRange(first.Calls - calls, 2, 4);
        Assert.Equal(new Rectangle(0, 25, 40, 20), last.Bounds);
        Assert.Same(panel, first.Parent);
        Assert.Same(panel, last.Parent);
        if (change == "hide") {
            Assert.Same(panel, second.Parent);
            Assert.False(second.Visible);
            Assert.Equal(old, second.Bounds);
        } else if (change == "move") {
            Assert.Same(destination, second.Parent);
            Assert.DoesNotContain(second, panel.Controls);
        } else {
            // Control.Dispose leaves membership intact. Layout must exclude the disposed
            // control without implicitly removing it or touching its old bounds.
            Assert.True(second.IsDisposed);
            Assert.Same(panel, second.Parent);
            Assert.Same(second, panel.Controls[1]);
            Assert.Equal(secondCalls, second.Calls);
            Assert.Equal(old, second.Bounds);
        }
    }

    [Fact]
    public void LayoutPanelDoesNotMaskApplicationArgumentErrorsDuringMutation()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new LayoutPanel { Strategy = new ExternalStack() };
        var first = panel.Controls.Add(new Probe());
        var second = panel.Controls.Add(new Probe());
        host.Show(panel, 240, 200);
        var error = new ArgumentException("Application failure after mutation.");
        first.Once = () => {
            second.Visible = false;
            throw error;
        };
        Assert.Same(error, Assert.Throws<ArgumentException>(() => panel.GetPreferredSize(Size.Empty)));
        Assert.Equal(new Size(40, 20), panel.GetPreferredSize(Size.Empty));
    }

    [Fact]
    public void LayoutPanelSharedInvalidationReachesHealthyPanelBeforeRethrowing()
    {
        using var host = ModernFormsTestHost.Create();
        var root = new Panel();
        var strategy = new ExternalStack();
        var left = root.Controls.Add(new LayoutPanel { Strategy = strategy });
        var right = root.Controls.Add(new LayoutPanel { Left = 240, Strategy = strategy });
        var first = left.Controls.Add(new Probe());
        var second = right.Controls.Add(new Probe());
        host.Show(root, 480, 200);
        var failure = new ArgumentException("Application measurement failed.");
        first.Once = () => throw failure;
        Assert.Same(failure, Assert.Throws<ArgumentException>(() => strategy.SetOffset(8)));
        Assert.Equal(8, second.Left);
        Assert.Equal(0, first.Left);
        left.PerformLayout();
        Assert.Equal(8, first.Left);
        left.Strategy = null;
        strategy.SetOffset(12);
        Assert.Equal(0, first.Left);
        Assert.Equal(12, second.Left);
    }

    private sealed class Probe : Control
    {
        internal Action? Once;
        internal int Calls;
        public override Size GetPreferredSize(Size proposedSize)
        {
            Calls++;
            var action = Once;
            Once = null;
            action?.Invoke();
            return new Size(40, 20);
        }
    }

    private sealed class ExternalStack : PanelLayoutStrategy
    {
        private int offset;
        internal void SetOffset(int value)
        {
            offset = value;
            InvalidateLayout();
        }

        public override Size Measure(PanelLayoutContext context, Size availableSize) => Place(context, false);
        public override void Arrange(PanelLayoutContext context, Size finalSize) => Place(context, true);

        private Size Place(PanelLayoutContext context, bool arrange)
        {
            int bottom = 0, width = 0;
            // Exercise a strategy which reads child references up front, before an earlier
            // measurement can retire one. The built-in stack instead reads by index on demand.
            var items = Enumerable.Range(0, context.Count).Select(index => context[index]).ToArray();
            for (int i = 0; i < items.Length; i++) {
                var item = items[i];
                var size = context.Measure(item, Size.Empty);
                int top = bottom + (i == 0 ? 0 : context.Spacing);
                if (arrange) context.Arrange(item, new Rectangle(new Point(offset, top), size));
                bottom = top + size.Height;
                width = Math.Max(width, offset + size.Width);
            }
            return new Size(width, bottom);
        }
    }
}
