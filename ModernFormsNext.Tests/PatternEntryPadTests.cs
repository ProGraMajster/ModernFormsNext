using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Accessibility;
using Xunit;
using static ModernFormsNext.ControlSurfacePointerAction;

namespace ModernFormsNext.Tests;

public sealed class PatternEntryPadTests
{
    [Theory]
    [InlineData(0, 8, true, new[] { 0, 4, 8 })]
    [InlineData(8, 0, true, new[] { 8, 4, 0 })]
    [InlineData(6, 2, true, new[] { 6, 4, 2 })]
    [InlineData(2, 0, true, new[] { 2, 1, 0 })]
    [InlineData(0, 6, true, new[] { 0, 3, 6 })]
    [InlineData(0, 8, false, new[] { 0, 8 })]
    public void FastReleaseUsesTraversalOrder(int from, int to, bool include, int[] expected)
    {
        using var f = new Fixture();
        f.Pad.IncludeSkippedNodes = include;
        f.Send(Down, from);
        Assert.True(f.Pad.Capture);
        Assert.Equal(PatternEntryState.Pending, f.Pad.State);
        Assert.Empty(f.Results);
        f.Send(Up, to);
        Assert.False(f.Pad.Capture);
        Assert.Equal(expected, Assert.Single(f.Results));
        f.Send(Up, to);
        Assert.Single(f.Results);
    }

    [Theory]
    [InlineData(false, new[] { 0, 1, 2 })]
    [InlineData(true, new[] { 0, 1, 2, 1, 0 })]
    public void ReversalCoalescesStationarySamples(bool repeat, int[] expected)
    {
        using var f = new Fixture();
        f.Pad.AllowRepeats = repeat;
        f.Send(Down, 0);
        f.Send(Move, 2);
        f.Send(Move, 2);
        f.Send(Up, 0);
        Assert.Equal(expected, Assert.Single(f.Results));
    }

    [Fact]
    public void AllowedSetIsCopiedAndUnavailableNodesCannotStartOrFinish()
    {
        using var f = new Fixture();
        int[] nodes = [0, 8, 8];
        f.Pad.AllowedNodes = nodes;
        nodes[0] = 4;
        Assert.Equal(new[] { 0, 8 }, f.Pad.AllowedNodes);
        f.Send(Down, 4);
        f.Send(Up, 8);
        f.Send(Down, 0);
        f.Send(Up, 4);
        Assert.Empty(f.Results);
        f.Send(Down, 0);
        f.Send(Up, 8);
        Assert.Equal(new[] { 0, 8 }, Assert.Single(f.Results));
    }

    [Theory]
    [InlineData("outside")]
    [InlineData("gap")]
    [InlineData("minimum")]
    [InlineData("capture")]
    [InlineData("cancel")]
    [InlineData("resize")]
    [InlineData("disable")]
    [InlineData("hide")]
    [InlineData("detach")]
    [InlineData("dispose")]
    [InlineData("policy")]
    [InlineData("second")]
    public void InterruptedPointerCannotCompleteOnLateRelease(string cause)
    {
        using var f = new Fixture();
        f.Pad.MinimumLength = 2;
        f.Send(Down, 0);
        switch (cause)
        {
            case "outside": f.Surface.ProcessPointer(Move, -10, 40); break;
            case "gap": f.Surface.ProcessPointer(Up, 80, 80); break;
            case "minimum": f.Send(Up, 0); break;
            case "capture": f.Pad.Capture = false; break;
            case "cancel": f.Send(Cancel, 0); break;
            case "resize": f.Pad.Width--; break;
            case "disable": f.Pad.Enabled = false; f.Pad.Enabled = true; break;
            case "hide": f.Pad.Visible = false; f.Pad.Visible = true; break;
            case "detach": f.Root.Controls.Remove(f.Pad); f.Root.Controls.Add(f.Pad); break;
            case "dispose": f.Pad.Dispose(); break;
            case "policy": f.Pad.AllowRepeats = true; break;
            case "second": f.Send(Down, 8, 7); f.Send(Up, 8, 7); break;
        }
        f.Send(Up, 8);
        Assert.Empty(f.Results);
        Assert.Equal(PatternEntryState.Cancelled, f.Pad.State);
        Assert.False(f.Pad.Capture);
    }

    [Fact]
    public void CompletionIsDetachedBeforeReentrantReplacement()
    {
        using var f = new Fixture();
        f.Pad.PatternCompleted += (_, e) =>
        {
            Assert.Equal(PatternEntryState.Completed, f.Pad.State);
            Assert.False(f.Pad.Capture);
            Assert.Throws<NotSupportedException>(() => ((IList<int>)e.Nodes)[0] = 7);
            if (f.Results.Count == 1)
            {
                f.Pad.Reset();
                f.Send(Down, 6, 9);
            }
        };
        f.Send(Down, 0);
        f.Send(Up, 2);
        Assert.Equal(PatternEntryState.Pending, f.Pad.State);
        f.Send(Up, 8, 9);
        Assert.Equal(2, f.Results.Count);
        Assert.Equal(new[] { 0, 1, 2 }, f.Results[0]);
        Assert.Equal(new[] { 6, 7, 8 }, f.Results[1]);
    }

    [Fact]
    public void KeyboardResetAndLengthOverflowDiscardAllInput()
    {
        using var f = new Fixture();
        f.Pad.Select();
        f.Pad.AllowRepeats = true;
        f.Key(Keys.Space);
        f.Surface.ResetKeyboardState();
        Assert.Equal(PatternEntryState.Cancelled, f.Pad.State);
        for (int i = 0; i < 257; i++)
        {
            if (i != 0) f.Key(i % 2 == 0 ? Keys.Left : Keys.Right);
            f.Key(Keys.Space);
        }
        f.Key(Keys.Enter);
        Assert.Equal(PatternEntryState.Cancelled, f.Pad.State);
        Assert.Empty(f.Results);
        f.Key(Keys.Space);
        f.Key(Keys.Enter);
        Assert.Equal(new[] { 0 }, Assert.Single(f.Results));
    }

    [Fact]
    public void AccessibleActionsAreStableAndNeverPublishValues()
    {
        using var f = new Fixture();
        int alternatives = 0;
        f.Pad.AlternativeRequested += (_, _) => alternatives++;
        f.Pad.AccessibleName = "Exercise";
        var root = f.Pad.AccessibilityObject;
        var children = Enumerable.Range(0, root.GetChildCount()).Select(i => root.GetChild(i)!).ToArray();
        Assert.Equal(12, children.Length);
        var metadata = children.Select(c => (c.Name, c.Description, c.Value, c.State)).ToArray();
        void Invoke(int index) => Assert.True(children[index].PerformAction(AccessibleActions.Invoke));
        Invoke(8);
        Invoke(0);
        Assert.Null(root.Value);
        Assert.Equal("Exercise", root.Name);
        Assert.Equal(metadata, children.Select(c => (c.Name, c.Description, c.Value, c.State)));
        Assert.All(children, c => Assert.Null(c.Value));
        Invoke(11);
        Assert.Equal(1, alternatives);
        Invoke(9);
        Assert.Empty(f.Results);
        Invoke(8);
        Invoke(0);
        Invoke(9);
        Assert.Equal(new[] { 8, 4, 0 }, Assert.Single(f.Results));
        f.Pad.AllowedNodes = [0];
        Assert.False(children[8].PerformAction(AccessibleActions.Invoke));
        f.Pad.Dispose();
        Assert.False(children[0].PerformAction(AccessibleActions.Invoke));
    }

    [Fact]
    public void BoundsAndDesignerMetadataProtectTransientState()
    {
        using var f = new Fixture();
        var pad = f.Pad;
        Assert.Throws<ArgumentOutOfRangeException>(() => pad.Columns = 9);
        Assert.Throws<ArgumentOutOfRangeException>(() => pad.Rows = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => pad.MinimumLength = 257);
        Assert.Throws<ArgumentOutOfRangeException>(() => pad.DotDiameter = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => pad.PathWidth = 49);
        Assert.Throws<ArgumentOutOfRangeException>(() => pad.AllowedNodes = [9]);
        foreach (string name in new[] { "State", "AllowedNodes" })
        {
            var property = TypeDescriptor.GetProperties(pad)[name]!;
            Assert.False(property.IsBrowsable);
            Assert.Equal(DesignerSerializationVisibility.Hidden, property.SerializationVisibility);
        }
        pad.Rows = pad.Columns = 8;
        pad.Select();
        foreach (int size in new[] { 0, 2, 12 })
        {
            pad.Size = new Size(size, size);
            f.Key(Keys.Space);
            f.Key(Keys.Enter);
        }
        Assert.Empty(f.Results);
    }

    [Fact]
    public void AllEightByEightRowsColumnsAndDiagonalsMatchDiscreteWalk()
    {
        using var f = new Fixture();
        f.Pad.Rows = f.Pad.Columns = 8;
        f.Pad.AllowedNodes = Enumerable.Range(0, 64).Except([9, 22, 36, 59]).ToArray();
        foreach (int step in new[] { 1, 8, 9, 7 })
        {
            int lines = step is 1 or 8 ? 8 : 1;
            for (int line = 0; line < lines; line++)
            {
                int first = step switch { 1 => line * 8, 8 => line, 7 => 7, _ => 0 };
                // Independent integer walk. No geometric projection or production hit testing.
                var walk = Enumerable.Range(0, 8).Select(i => first + i * step)
                    .Where(i => i is not (9 or 22 or 36 or 59)).ToArray();
                foreach (var expected in new[] { walk, walk.Reverse().ToArray() })
                {
                    void At(ControlSurfacePointerAction action, int i)
                        => f.Surface.ProcessPointer(17, action, i % 8 * 30 + 15, i / 8 * 30 + 15);
                    At(Down, expected[0]);
                    At(Up, expected[^1]);
                    Assert.Equal(expected, Assert.Single(f.Results));
                    f.Results.Clear();
                }
            }
        }
    }

    [Fact]
    public void ClickResetAndNewContactRetireTheOldRelease()
    {
        using var f = new Fixture();
        bool replace = true;
        f.Pad.Click += (_, _) =>
        {
            if (!replace) return;
            replace = false;
            f.Pad.Reset();
            f.Send(Down, 8, 7);
        };
        f.Send(Down, 0);
        f.Send(Up, 0);
        Assert.Empty(f.Results);
        Assert.True(f.Pad.Capture);
        f.Send(Up, 6, 7);
        Assert.Equal(new[] { 8, 7, 6 }, Assert.Single(f.Results));
    }

    [Fact]
    public void AncestorRemovalAndResetRetireKeyboardAndPointerInput()
    {
        using var f = new Fixture();
        var nested = f.Root.Controls.Add(new Panel { Size = new Size(250, 250) });
        nested.Controls.Add(f.Pad);
        f.Pad.Select();
        f.Key(Keys.Space);
        Assert.Equal(PatternEntryState.Pending, f.Pad.State);
        f.Root.Controls.Remove(nested);
        Assert.Equal(PatternEntryState.Cancelled, f.Pad.State);
        f.Root.Controls.Add(nested);
        f.Send(Down, 0);
        f.Pad.Reset();
        f.Send(Up, 8);
        Assert.Equal(PatternEntryState.Idle, f.Pad.State);
        Assert.Empty(f.Results);
    }

    private sealed class Fixture : IDisposable
    {
        internal readonly Panel Root = new() { Size = new Size(300, 300) };
        internal readonly PatternEntryPad Pad;
        internal readonly SkiaControlSurface Surface;
        internal readonly List<IReadOnlyList<int>> Results = [];

        internal Fixture()
        {
            Pad = Root.Controls.Add(new PatternEntryPad());
            Pad.PatternCompleted += (_, e) => Results.Add(e.Nodes);
            Surface = new SkiaControlSurface(Root);
            Surface.Resize(300, 300);
        }

        internal void Send(ControlSurfacePointerAction action, int node, int id = 0)
            => Surface.ProcessPointer(id, action, node % 3 * 80 + 40, node / 3 * 80 + 40);

        internal void Key(Keys key)
        {
            Surface.ProcessKeyDown(key);
            Surface.ProcessKeyUp(key);
        }

        public void Dispose()
        {
            Surface.Dispose();
            Root.Dispose();
        }
    }
}
