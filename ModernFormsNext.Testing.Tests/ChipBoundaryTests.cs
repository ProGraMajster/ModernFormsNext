using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Drawing;
using ModernFormsNext.Accessibility;
using ModernFormsNext.WindowKit.Input;
using SkiaSharp;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class ChipBoundaryTests
{
    [Fact]
    public void DisplacementVetoPreventsInvalidationAndRetryPublishesInOrder()
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup { SelectionRequired = true };
        var a = group.Controls.Add(new Chip { Key = "a", Kind = ChipKind.Choice });
        var b = group.Controls.Add(new Chip { Key = "b", Kind = ChipKind.Choice });
        host.Show(group, 400, 120);
        var events = new List<string>();
        bool veto = true;
        b.CheckedChanging += (_, _) => events.Add("approve b");
        a.CheckedChanging += (_, e) => { events.Add("approve a"); e.Cancel = veto; };
        a.Invalidated += (_, _) => events.Add("invalidate a");
        b.Invalidated += (_, _) => events.Add("invalidate b");
        a.CheckedChanged += (_, _) => events.Add("changed a");
        b.CheckedChanged += (_, _) => events.Add("changed b");
        Assert.False(b.Activate());
        Assert.Equal(["approve b", "approve a"], events);
        Assert.Equal("a", Assert.Single(group.SelectedKeys));
        events.Clear();
        veto = false;
        Assert.True(b.Activate());
        Assert.Equal(["approve b", "approve a", "invalidate a", "invalidate b", "changed a", "changed b"], events);
        Assert.Equal("b", Assert.Single(group.SelectedKeys));
    }

    [Theory]
    [InlineData("activate")]
    [InlineData("disable")]
    [InlineData("hide")]
    public void InvalidatedSeesCommittedRequiredSelection(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup { SelectionRequired = true };
        var a = group.Controls.Add(new Chip { Key = "a", Kind = ChipKind.Filter });
        var b = group.Controls.Add(new Chip { Key = "b", Kind = ChipKind.Filter });
        host.Show(group, 400, 120);
        Assert.Equal("a", Assert.Single(group.SelectedKeys));
        var observed = new List<string[]>();
        a.Invalidated += (_, _) => observed.Add(group.SelectedKeys.ToArray());
        if (action == "activate") Assert.True(b.Activate());
        else if (action == "disable") a.Enabled = false;
        else a.Visible = false;
        Assert.NotEmpty(observed);
        Assert.All(observed, keys => Assert.Equal("b", Assert.Single(keys)));
    }

    [Theory]
    [InlineData("activate")]
    [InlineData("disable")]
    [InlineData("hide")]
    public void InvalidatedFailureKeepsCommitAndAllowsRetry(string action)
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup { SelectionRequired = true };
        var a = group.Controls.Add(new Chip { Key = "a", Kind = ChipKind.Filter });
        var b = group.Controls.Add(new Chip { Key = "b", Kind = ChipKind.Filter });
        host.Show(group, 400, 120);
        var failure = new InvalidOperationException("observer");
        bool armed = true;
        a.Invalidated += (_, _) =>
        {
            if (!armed) return;
            armed = false;
            throw failure;
        };
        Assert.Same(failure, Record.Exception(() =>
        {
            if (action == "activate") b.Activate();
            else if (action == "disable") a.Enabled = false;
            else a.Visible = false;
        }));
        Assert.Equal("b", Assert.Single(group.SelectedKeys));
        a.Enabled = a.Visible = true;
        Assert.True(a.Activate());
        Assert.Equal("a", Assert.Single(group.SelectedKeys));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InvalidatedCanRemoveCommittedTargetWithoutStaleNotification(bool repair, bool fail)
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup { SelectionRequired = true };
        var a = group.Controls.Add(new Chip { Key = "a", Kind = ChipKind.Filter });
        using var b = group.Controls.Add(new Chip { Key = "b", Kind = ChipKind.Filter });
        var c = group.Controls.Add(new Chip { Key = "c", Kind = ChipKind.Filter });
        host.Show(group, 400, 120);
        var failure = new InvalidOperationException("after removal");
        string expected = repair ? "c" : "a";
        int stale = 0;
        b.CheckedChanged += (_, _) => stale++;
        bool retry = false;
        a.CheckedChanged += (_, _) =>
        {
            if (retry) return;
            Assert.Equal(expected, Assert.Single(group.SelectedKeys));
            if (!repair && !a.Checked) stale++;
        };
        bool armed = true;
        a.Invalidated += (_, _) =>
        {
            if (!armed) return;
            armed = false;
            Assert.Equal("b", Assert.Single(group.SelectedKeys));
            Assert.False(c.Activate());
            group.Controls.Remove(b);
            Assert.Equal(expected, Assert.Single(group.SelectedKeys));
            if (fail) throw failure;
        };
        void Change()
        {
            if (repair) a.Enabled = false;
            else Assert.True(b.Activate());
        }
        if (fail) Assert.Same(failure, Record.Exception(Change));
        else Change();
        Assert.False(armed);
        Assert.Null(b.Parent);
        Assert.Equal(0, stale);
        Assert.Equal(expected, Assert.Single(group.SelectedKeys));
        retry = true;
        a.Enabled = true;
        Assert.True((repair ? a : c).Activate());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AncestorAvailabilityPreservesKeysButRetiresGestures(bool multiple)
    {
        using var host = ModernFormsTestHost.Create();
        var form = new Form();
        var panel = form.Controls.Add(new Panel { Bounds = new(0, 0, 480, 180) });
        var group = panel.Controls.Add(new ChipGroup { Width = 460, Multiple = multiple, SelectionRequired = true });
        var rows = new[] { "a", "b", "c" }.Select(key => group.Controls.Add(new Chip
            { Key = key, Text = key, Kind = ChipKind.Filter, Removable = true })).ToArray();
        host.Show(form, 500, 240);
        rows[1].Activate();
        if (multiple) { rows[0].Activate(); rows[2].Activate(); }
        string[] expected = multiple ? ["b", "c"] : ["b"];
        Assert.Equal(expected, group.SelectedKeys);
        var peer = rows[1].AccessibilityObject;
        var close = peer.GetChild(0)!;
        int removed = 0;
        rows[1].Removing += (_, e) => { removed++; e.Cancel = true; };
        void Cycle(Action hide, Action show)
        {
            rows[1].Select();
            host.Input.KeyDown(Keys.Space);
            hide();
            Assert.Equal(expected, group.SelectedKeys);
            Assert.False(rows[1].Activate());
            Assert.False(rows[1].RequestRemoval());
            Assert.False(peer.PerformAction(AccessibleActions.Toggle));
            Assert.False(close.PerformAction(AccessibleActions.Invoke));
            show();
            host.Input.KeyUp(Keys.Space);
            Assert.Equal(expected, group.SelectedKeys);
            Assert.Equal(0, removed);
        }
        foreach (var container in new Control[] { group, panel })
        {
            Cycle(() => container.Visible = false, () => container.Visible = true);
            Cycle(() => container.Enabled = false, () => container.Enabled = true);
        }
        Cycle(form.Hide, form.Show);
        var screen = rows[1].PointToScreen(new Point(10, 15));
        var p = new Point(screen.X - form.Location.X, screen.Y - form.Location.Y);
        host.Input.PointerDown(p);
        Assert.True(rows[1].Capture);
        panel.Visible = false;
        panel.Visible = true;
        host.Input.PointerUp(p);
        Assert.Equal(expected, group.SelectedKeys);
        rows[1].Visible = false;
        Assert.Equal(multiple ? "c" : "a", Assert.Single(group.SelectedKeys));
        rows[1].Visible = true;
        rows[multiple ? 2 : 0].Enabled = false;
        Assert.Equal(multiple ? "a" : "b", Assert.Single(group.SelectedKeys));
        group.Enabled = false;
        foreach (var row in rows) row.Enabled = false;
        group.Enabled = true;
        Assert.Empty(group.SelectedKeys);
        rows[2].Enabled = true;
        Assert.Equal("c", Assert.Single(group.SelectedKeys));
    }

    [Fact]
    public void PassiveTabAndRovingFocusOnlyVisitActionableParts()
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup();
        var first = group.Controls.Add(new Chip { Kind = ChipKind.Action, Text = "Run" });
        var passive = group.Controls.Add(new Chip { Text = "Status" });
        var tag = group.Controls.Add(new Chip { Text = "Tag", Removable = true });
        var last = group.Controls.Add(new Chip { Kind = ChipKind.Filter, Text = "Last" });
        host.Show(group, 600, 120);
        Assert.False(passive.TabStop);
        Assert.False(passive.CanSelect);
        Assert.Equal(AccessibleActions.None, passive.AccessibilityObject.SupportedActions);
        Assert.False(tag.CanSelect);
        Assert.Equal(AccessibleActions.None, tag.AccessibilityObject.SupportedActions);
        var close = tag.AccessibilityObject.GetChild(0)!;
        Assert.Equal("Tag", tag.AccessibilityObject.Name);
        Assert.Equal("Remove Tag", close.Name);
        first.Select();
        host.Input.Tab();
        Assert.Same(close, host.FocusedControl?.AccessibilityObject);
        host.Input.Tab();
        Assert.Same(last, host.FocusedControl);
        group.RovingFocus = true;
        host.Input.PressKey(Keys.Left);
        Assert.Same(close, host.FocusedControl?.AccessibilityObject);
        host.Input.PressKey(Keys.Left);
        Assert.Same(first, host.FocusedControl);
        host.Input.PressKey(Keys.Right);
        Assert.Same(close, host.FocusedControl?.AccessibilityObject);
        host.Input.PressKey(Keys.Enter);
        Assert.Null(tag.Parent);
        Assert.Same(last, host.FocusedControl);
        tag.Dispose();
    }

    [Fact]
    public void ZeroAndNarrowTargetsHaveUsableGeometryOrNoAction()
    {
        using var host = ModernFormsTestHost.Create();
        var panel = new Panel();
        var tag = panel.Controls.Add(new Chip { Text = "Tag", Removable = true, Bounds = new(12, 10, 36, 34) });
        host.Show(panel, 220, 110);
        int requests = 0;
        tag.RemovalRequested += (_, _) => requests++;
        var body = tag.AccessibilityObject;
        var close = body.GetChild(0)!;
        Assert.Equal(18, close.Bounds.Width);
        Assert.Equal(body.Bounds.Right, close.Bounds.Right);
        Assert.Same(body, body.HitTest(body.Bounds.Left + 1, body.Bounds.Top + 8));
        Assert.Same(close, body.HitTest(close.Bounds.Left + 1, close.Bounds.Top + 8));
        host.Input.Click(new Point(17, 25));
        Assert.Equal(0, requests);
        host.Input.Click(new Point(44, 25));
        Assert.Equal(1, requests);
        tag.Width = 0;
        Assert.Equal(0, body.GetChildCount());
        Assert.False(close.PerformAction(AccessibleActions.Invoke));
        Assert.False(tag.RequestRemoval());
        tag.Width = 1;
        Assert.True(close.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(2, requests);
        tag.Height = 0;
        Assert.Equal(0, body.GetChildCount());
        tag.Kind = ChipKind.Action;
        Assert.False(body.PerformAction(AccessibleActions.Invoke));
        Assert.False(tag.CanSelect);
    }

    [Fact]
    public void FailedPreparationPreservesCommittedTreeAndReleasesOnlyFreshResults()
    {
        using var host = ModernFormsTestHost.Create();
        var group = new ChipGroup();
        host.Show(group);
        var prior = new Source(new ChipItem("original", () => new Chip()));
        group.ItemsSource = prior;
        var original = Assert.Single(group.Controls);
        var error = new InvalidOperationException("factory");
        var fresh = new Chip();
        var candidate = new Source(new("fresh", () => fresh), new("fail", () => throw error));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => group.ItemsSource = candidate));
        Assert.True(fresh.IsDisposed);
        var duplicate = new Chip();
        Assert.Throws<InvalidOperationException>(() => group.ItemsSource =
            [new("first", () => duplicate), new("second", () => duplicate)]);
        Assert.True(duplicate.IsDisposed);
        using var outside = new Panel();
        var owned = outside.Controls.Add(new Chip());
        Assert.Throws<InvalidOperationException>(() => group.ItemsSource = [new("external", () => owned)]);
        Assert.Same(outside, owned.Parent);
        Assert.False(owned.IsDisposed);
        Assert.Same(original, Assert.Single(group.Controls));
        Assert.Equal((1, 0), (prior.Subscriptions, candidate.Subscriptions));
        candidate[1] = new("retry", () => new Chip());
        candidate[0] = new("fresh", () => new Chip());
        group.ItemsSource = candidate;
        Assert.True(original.IsDisposed);
        Assert.Equal((0, 1), (prior.Subscriptions, candidate.Subscriptions));
        group.Dispose();
        Assert.Equal(0, candidate.Subscriptions);
    }

    [Theory]
    [InlineData("added")]
    [InlineData("removed")]
    [InlineData("visible")]
    [InlineData("size")]
    [InlineData("dispose")]
    [InlineData("move")]
    [InlineData("move-then-throw")]
    [InlineData("dispose-group")]
    [InlineData("move-size")]
    [InlineData("move-visible")]
    [InlineData("move-removed-then-throw")]
    [InlineData("dispose-size")]
    [InlineData("dispose-visible")]
    public void FailedPublicationReleasesPartialSnapshotAndAllowsRetry(string phase)
    {
        using var host = ModernFormsTestHost.Create();
        using var outside = new Panel();
        var group = new ChipGroup { SelectionRequired = true };
        host.Show(group);
        var created = new List<(Chip Chip, Content Content)>();
        var error = new InvalidOperationException("observer");
        bool armed = false;
        void Observe(Chip chip, string point)
        {
            if (!armed || point != phase) return;
            armed = false;
            if (phase is "dispose" or "dispose-size" or "dispose-visible") chip.Dispose();
            else if (phase == "dispose-group") group.Dispose();
            else if (phase.StartsWith("move", StringComparison.Ordinal))
            {
                outside.Controls.Add(chip);
                if (phase.EndsWith("then-throw", StringComparison.Ordinal)) throw error;
            }
            else throw error;
        }
        Chip Create()
        {
            var content = new Content();
            var chip = new Chip { Text = "a", Kind = ChipKind.Filter, Content = content, Removable = true };
            created.Add((chip, content));
            chip.VisibleChanged += (_, _) =>
            {
                if (chip.Parent != group) return;
                Observe(chip, "visible");
                Observe(chip, "move-visible");
                Observe(chip, "dispose-visible");
            };
            chip.SizeChanged += (_, _) =>
            {
                Observe(chip, "size");
                Observe(chip, "move-size");
                Observe(chip, "dispose-size");
            };
            return chip;
        }
        var prior = new Source(new("previous", Create), new("old", Create));
        group.ItemsSource = prior;
        var retired = group.Controls[0].AccessibilityObject;
        var next = new Source(new("new", Create), new("other", Create));
        group.ControlAdded += (_, e) =>
        {
            var chip = (Chip)e.Value;
            foreach (var point in new[] { "added", "dispose", "move", "move-then-throw", "dispose-group" })
                Observe(chip, point);
        };
        group.ControlRemoved += (_, e) =>
        {
            Observe((Chip)e.Value, "removed");
            Observe((Chip)e.Value, "move-removed-then-throw");
        };
        armed = true;
        var failure = Record.Exception(() => group.ItemsSource = next);
        Assert.False(armed);
        if (phase is "dispose" or "move" or "dispose-group" or "move-size" or "move-visible" or "dispose-size" or "dispose-visible")
            Assert.IsAssignableFrom<InvalidOperationException>(failure);
        else Assert.Same(error, failure);
        Assert.False(retired.PerformAction(AccessibleActions.Toggle));
        Assert.Equal((0, 0), (prior.Subscriptions, next.Subscriptions));
        Assert.Null(group.ItemsSource);
        foreach (var pair in created)
        {
            bool transferred = pair.Chip.Parent == outside;
            Assert.Equal(!transferred, pair.Chip.IsDisposed);
            Assert.Equal(transferred ? 0 : 1, pair.Content.Disposals);
        }
        if (phase.StartsWith("move", StringComparison.Ordinal)) Assert.Single(outside.Controls);
        if (phase == "dispose-group") { Assert.True(group.IsDisposed); return; }
        Assert.Empty(group.Controls);
        group.ItemsSource = next;
        Assert.Equal("new", Assert.Single(group.SelectedKeys));
        Assert.Equal(2, group.Controls.OfType<Chip>().Select(c => c.Key).Distinct().Count());
        group.RefreshItems();
        Assert.Equal(1, next.Subscriptions);
        group.Dispose();
        Assert.Equal(0, next.Subscriptions);
    }

    private sealed class Source(params ChipItem[] items) : Collection<ChipItem>(items.ToList()), INotifyCollectionChanged
    {
        internal int Subscriptions;
        public event NotifyCollectionChangedEventHandler? CollectionChanged { add => Subscriptions++; remove => Subscriptions--; }
    }

    private sealed class Content : IChipContent
    {
        internal int Disposals;
        public void Dispose() => Disposals++;
        public void Draw(Chip chip, SKCanvas canvas, Rectangle bounds) { }
    }
}
