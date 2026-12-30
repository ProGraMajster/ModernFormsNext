using System.Drawing;
using ModernFormsNext.Layout;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class LayoutPanelTests
{
    private sealed class Strategy : PanelLayoutStrategy
    {
        public Action<PanelLayoutContext, Size>? OnArrange;
        public Func<PanelLayoutContext, Size, Size>? OnMeasure;
        public int Calls;
        public void Refresh() => InvalidateLayout();
        public override Size Measure(PanelLayoutContext c, Size s) => OnMeasure?.Invoke(c, s) ?? new Size(30, 20);
        public override void Arrange(PanelLayoutContext c, Size s)
        {
            Calls++;
            if (OnArrange != null) OnArrange(c, s);
            else for (int i = 0; i < c.Count; i++) c.Arrange(c[i], new Rectangle(5, i * 20, 30, 20));
        }
    }

    [Fact]
    public void StackMeasuresNestedAutoSizeAndMirrorsWithoutHiddenGaps()
    {
        using var outer = new LayoutPanel { Width = 200, RightToLeft = RightToLeft.Yes };
        var panel = outer.Controls.Add(new LayoutPanel { AutoSize = true, Padding = new Padding(3, 5, 7, 9), Spacing = 6 });
        var first = panel.Controls.Add(new Panel { Size = new Size(60, 20) });
        var hidden = panel.Controls.Add(new Panel { Visible = false, Bounds = new(11, 22, 500, 700) });
        var last = panel.Controls.Add(new Panel { Size = new Size(30, 40) });
        Assert.Equal(new Size(70, 80), panel.GetPreferredSize(Size.Empty));
        Assert.Equal(new Rectangle(130, 0, 70, 80), panel.Bounds);
        Assert.Equal(new Rectangle(3, 5, 60, 20), first.Bounds);
        Assert.Equal(new Rectangle(33, 31, 30, 40), last.Bounds);
        Assert.Equal(new Rectangle(11, 22, 500, 700), hidden.Bounds);
        panel.Spacing = 10;
        Assert.Equal(84, panel.Height);
        Assert.Equal(35, last.Top);
    }

    [Fact]
    public void ScrollViewportReflowsAfterLateBarAndClearsHiddenExtent()
    {
        using var p = new LayoutPanel { Size = new(200, 100), AutoScroll = true, Padding = new Padding(3, 5, 7, 9) };
        var item = p.Controls.Add(new Panel { Size = new(20, 20) });
        var strategy = new Strategy { OnArrange = (c, s) => {
            if (c.Count > 0) c.Arrange(c[0], new(0, 0, s.Width, 200));
        }};
        p.Strategy = strategy;
        Assert.Equal(new Rectangle(3, 5, 175, 200), item.Bounds);
        Assert.Equal(114, p.VerticalScrollProperties.Maximum);
        Assert.Equal(86, p.DisplayRectangle.Height);
        item.Visible = false;
        Assert.Equal(190, p.DisplayRectangle.Width);
        Assert.Equal(0, p.VerticalScrollProperties.Value);
    }

    [Fact]
    public void ReplacementDuringCallbacksDiscardsOldResultsAndUnsubscribes()
    {
        using var p = new LayoutPanel { Padding = new Padding(2) };
        var item = p.Controls.Add(new Panel { Tag = "lead" });
        var next = new Strategy();
        var old = new Strategy { OnArrange = (c, _) => {
            Assert.Equal("lead", c[0].Tag);
            c.Arrange(item, new(0, 0, 99, 99));
            p.Strategy = next;
        }};
        item.SizeChanged += (_, _) => Assert.NotEqual(99, item.Width);
        p.Strategy = old;
        Assert.Equal(new Rectangle(7, 2, 30, 20), item.Bounds);
        int calls = next.Calls;
        old.Refresh();
        Assert.Equal(calls, next.Calls);
        next.Refresh();
        Assert.Equal(calls + 1, next.Calls);
        next.OnMeasure = (c, s) => {
            Assert.Equal(new Size(96, 46), s);
            Assert.Equal(new Padding(2), c.Padding);
            p.Strategy = new Strategy();
            return new Size(100, 100);
        };
        Assert.Equal(new Size(34, 24), p.GetPreferredSize(new Size(100, 50)));
        Assert.Same(p, item.Parent);
    }

    [Fact]
    public void MutationRetriesAndContiguousInvalidationsAreBounded()
    {
        using var p = new LayoutPanel();
        var s = new Strategy();
        s.OnArrange = (c, _) => {
            if (c.Count == 0) p.Controls.Add(new Panel());
            else c.Arrange(c[0], new(0, 1, 10, 10));
        };
        p.Strategy = s;
        Assert.Equal(1, Assert.Single(p.Controls).Top);
        int before = s.Calls;
        s.OnArrange = (_, _) => p.PerformLayout();
        Assert.Throws<InvalidOperationException>(s.Refresh);
        Assert.Equal(8, s.Calls - before);
        p.Strategy = null;
        Assert.Equal(0, p.Controls[0].Top);
    }

    [Fact]
    public void FailureLeavesStagedBoundsUnappliedAndExpiresContext()
    {
        using var p = new LayoutPanel();
        var item = p.Controls.Add(new Panel { Size = new(70, 40) });
        var original = item.Bounds;
        PanelLayoutContext? saved = null;
        var s = new Strategy { OnArrange = (c, _) => {
            saved = c;
            c.Arrange(item, new(2, 3, 10, 20));
            throw new ApplicationException();
        }};
        Assert.Throws<ApplicationException>(() => p.Strategy = s);
        Assert.Throws<InvalidOperationException>(() => saved!.Count);
        Assert.Equal(original, item.Bounds);
        using var foreign = new Panel();
        s.OnArrange = (c, _) => c.Arrange(foreign, Rectangle.Empty);
        Assert.Throws<ArgumentException>(s.Refresh);
        foreign.Dispose();
        Assert.Throws<ArgumentException>(s.Refresh);
        s.OnArrange = (c, _) => { c.Arrange(item, Rectangle.Empty); c.Arrange(item, Rectangle.Empty); };
        Assert.Throws<InvalidOperationException>(s.Refresh);
        s.OnArrange = (c, _) => c.Arrange(item, new(int.MaxValue, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(s.Refresh);
        s.OnMeasure = (_, _) => new Size(-1, 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => p.GetPreferredSize(Size.Empty));
        s.OnMeasure = (_, _) => throw new ApplicationException();
        Assert.Throws<ApplicationException>(() => p.GetPreferredSize(Size.Empty));
        p.Strategy = null;
        Assert.Equal(original, item.Bounds);
        Assert.Throws<ArgumentOutOfRangeException>(() => p.Spacing = -1);
    }

    [Fact]
    public void StableStackMeasuresEachParticipatingChildOncePerPass()
    {
        using var panel = new LayoutPanel { Spacing = 2 };
        panel.SuspendLayout();
        var children = Enumerable.Range(0, 128)
            .Select(i => panel.Controls.Add(new Probe { AutoSize = true, Visible = i % 4 != 0 }))
            .ToArray();
        panel.ResumeLayout();
        foreach (var child in children) child.Queries = 0;

        Assert.Equal(new Size(20, 1150), panel.GetPreferredSize(Size.Empty));
        panel.PerformLayout();
        Assert.Equal(1140, children[^1].Top);
        // Effective Visible is false under a detached root. Participation follows authored visibility.
        Assert.All(children, (child, index) => Assert.Equal(index % 4 == 0 ? 0 : 2, child.Queries));
    }

    private sealed class Probe : Control
    {
        public int Queries;
        public override Size GetPreferredSize(Size proposedSize)
        {
            Queries++;
            return new Size(20, 10);
        }
    }

    [Fact]
    public void InvalidatedMeasureExpiresAndPaddingOverflowCannotChangeBounds()
    {
        using var panel = new LayoutPanel { Padding = new Padding(1) };
        var item = panel.Controls.Add(new Panel { Size = new(30, 20) });
        var strategy = new Strategy();
        panel.Strategy = strategy;
        var original = item.Bounds;
        PanelLayoutContext? saved = null;
        int calls = 0;
        strategy.OnMeasure = (c, _) => {
            saved = c;
            calls++;
            strategy.Refresh();
            return Size.Empty;
        };
        Assert.Throws<InvalidOperationException>(() => panel.GetPreferredSize(Size.Empty));
        Assert.Equal(8, calls);
        Assert.Throws<InvalidOperationException>(() => saved!.Measure(item, Size.Empty));
        strategy.OnMeasure = (_, _) => new Size(int.MaxValue, 1);
        Assert.Throws<OverflowException>(() => panel.GetPreferredSize(Size.Empty));
        strategy.OnArrange = (c, _) => c.Arrange(item, new(0, 0, int.MaxValue, 1));
        Assert.Throws<OverflowException>(strategy.Refresh);
        Assert.Equal(original, item.Bounds);
        panel.Strategy = null;
        Assert.Equal(new Rectangle(1, 1, 30, 20), item.Bounds);
    }

    [Fact]
    public void MeasureReturnsTheFinalStrategySizeAfterAnArrangeTimeReplacement()
    {
        using var panel = new LayoutPanel();
        var item = panel.Controls.Add(new Panel());
        var final = new Strategy {
            OnMeasure = (_, _) => new Size(30, 30),
            OnArrange = (c, _) => c.Arrange(item, new Rectangle(0, 0, 30, 30))
        };
        var intermediate = new Strategy {
            OnMeasure = (_, _) => new Size(20, 20),
            OnArrange = (_, _) => panel.Strategy = final
        };
        panel.Strategy = new Strategy {
            OnMeasure = (_, _) => {
                panel.Strategy = intermediate;
                return new Size(12, 12);
            }
        };

        Assert.Equal(new Size(30, 30), panel.GetPreferredSize(Size.Empty));
        Assert.Same(final, panel.Strategy);
        Assert.Equal(new Size(30, 30), item.Size);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExpiredContextsDoNotKeepDetachedTreeAlive(bool fail)
    {
        var (contexts, parent, child) = CaptureContexts(fail);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(parent.IsAlive);
        Assert.False(child.IsAlive);
        Assert.All(contexts, context => Assert.Throws<InvalidOperationException>(() => context.Count));
        GC.KeepAlive(contexts);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static (List<PanelLayoutContext>, WeakReference, WeakReference) CaptureContexts(bool fail)
    {
        var contexts = new List<PanelLayoutContext>();
        using var panel = new LayoutPanel();
        var child = panel.Controls.Add(new Control());
        var strategy = new Strategy();
        panel.Strategy = strategy;
        strategy.OnArrange = (c, _) => {
            contexts.Add(c);
            c.Arrange(c[0], new(0, 0, 20, 20));
            if (fail) throw new ApplicationException();
            if (contexts.Count == 1) strategy.Refresh();
        };
        strategy.OnMeasure = (c, _) => {
            contexts.Add(c);
            if (fail) throw new ApplicationException();
            return new Size(20, 20);
        };
        if (fail) {
            Assert.Throws<ApplicationException>(strategy.Refresh);
            Assert.Throws<ApplicationException>(() => panel.GetPreferredSize(Size.Empty));
        } else {
            strategy.Refresh();
            panel.GetPreferredSize(Size.Empty);
        }
        Assert.Equal(fail ? 2 : 3, contexts.Count);
        return (contexts, new WeakReference(panel), new WeakReference(child));
    }
}
