using ModernFormsNext.WindowKit.Platform.Accessibility;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class RecordComparisonViewTests
{
    private static RecordComparisonRow Field(string key) =>
        new(key, "Field " + key, new RecordDisplayValue("old"), new RecordDisplayValue("new"), RecordChangeKind.Modified, true);

    private static CollectionView List(RecordComparisonView review)
        => Assert.Single(review.Controls.OfType<CollectionView>());

    [Fact]
    public void ChoiceNotificationsTargetTheFilteredLogicalFieldAndItsDecisionButtons()
    {
        using var review = new RecordComparisonView { Size = new(320, 480), ChangedOnly = true };
        using var surface = new SkiaControlSurface(review);
        review.SetRows([Field("hidden") with { Kind = RecordChangeKind.Unchanged }, Field("a"), Field("b")]);
        var peer = List(review).AccessibilityObject.GetChild(1)!;
        var events = new List<(long, AccessibleEvents)>();
        ((IPlatformAccessibilitySurface)surface).AccessibilityNotification += (source, id, _, _) =>
            events.Add((source.GetRuntimeId(), (AccessibleEvents)id));
        var changes = new List<AccessibleEvents>();
        peer.ClientNotification += (_, e) => changes.Add(e.EventId);
        Assert.True(review.TryChoose("b", RecordChoice.Use));
        Assert.Equal(AccessibleEvents.NameChange, Assert.Single(changes));
        Assert.EndsWith(". Use", peer.Name);
        Assert.Equal(new[]
        {
            (peer.RuntimeId, AccessibleEvents.NameChange),
            (peer.GetChild(0)!.RuntimeId, AccessibleEvents.StateChange),
            (peer.GetChild(1)!.RuntimeId, AccessibleEvents.StateChange)
        }, events);
    }

    [Fact]
    public void MissingNullEmptyAndExplicitStatusHaveDistinctLogicalDescriptions()
    {
        using var review = new RecordComparisonView { Size = new(320, 420), Labels = new(Before: "Previous", After: "Proposal") };
        using var surface = new SkiaControlSurface(review);
        review.SetRows([new("a", "Title", null, new RecordDisplayValue(null), RecordChangeKind.Added),
            new("b", "Tags", new RecordDisplayValue(""), new RecordDisplayValue(""), RecordChangeKind.Modified)]);
        var root = List(review).AccessibilityObject;
        Assert.Equal("Title, Added. Previous: (missing). Proposal: (null)", root.GetChild(0)!.Name);
        Assert.Equal("Tags, Modified. Previous: (empty). Proposal: (empty)", root.GetChild(1)!.Name);
        Assert.Equal(1, root.GetChild(0)!.GetChildCount());
        Assert.Equal("Details", root.GetChild(0)!.GetChild(0)!.Name);
        Assert.False(review.TryChoose("a", RecordChoice.Use));
        review.ChangedOnly = true;
        Assert.Equal(2, root.GetChildCount());
    }

    [Fact]
    public void SnapshotRejectsDuplicatesAtomicallyAndKeepsOnlyExplicitUnchangedProposals()
    {
        using var review = new RecordComparisonView { Size = new(600, 400) };
        using var surface = new SkiaControlSurface(review);
        var a = Field("A");
        var b = Field("a") with { Kind = RecordChangeKind.Unchanged };
        var source = new[] { a, b, Field("other") };
        int changes = 0;
        review.ChoicesChanged += (_, _) => changes++;
        review.SetRows(source);
        source[0] = b;
        Assert.True(review.TryChoose("A", RecordChoice.Use));
        Assert.True(review.TryChoose("a", RecordChoice.Keep));
        var root = List(review).AccessibilityObject;
        var old = root.GetChild(0);
        Assert.Throws<ArgumentException>(() => review.SetRows([b, a, b]));
        Assert.Throws<ArgumentException>(() => review.SetRows([a with { Key = " " }]));
        Assert.Throws<ArgumentException>(() => review.SetRows([a with { Kind = (RecordChangeKind)99 }]));
        Assert.Same(old, root.GetChild(0));
        review.SetRows([b, a with { }, Field("other")]);
        review.ChangedOnly = true;
        Assert.False(review.TryChoose("a", RecordChoice.Use));
        Assert.Equal(RecordChoice.Use, Assert.Single(review.GetChoices()).Value);
        Assert.Equal(RecordChoice.Keep, review.GetChoices(true)["a"]);
        Assert.Equal(2, changes);
        review.SetRows([a with { After = new RecordDisplayValue("different") }]);
        Assert.Empty(review.GetChoices(true));
        Assert.Equal(3, changes);
        review.SetRows([a, b]);
        Assert.Empty(review.GetChoices(true));
    }

    [Fact]
    public void OffscreenChoicesAndRecyclingStayBoundedAndRetireAfterFilter()
    {
        using var review = new RecordComparisonView { Size = new(320, 480) };
        using var surface = new SkiaControlSurface(review);
        review.SetRows(Enumerable.Range(0, 10_000).Select(i => Field(i.ToString())));
        var list = List(review);
        var root = list.AccessibilityObject;
        var last = root.GetChild(9999)!;
        Assert.True(last.Bounds.IsEmpty);
        Assert.StartsWith("Field 9999, Modified", last.Name);
        var use = last.GetChild(1)!;
        Assert.Equal("Use", use.Name);
        Assert.Equal(AccessibleActions.Invoke, use.SupportedActions);
        Assert.True(use.PerformAction(AccessibleActions.Invoke));
        Assert.True(last.Bounds.IsEmpty);
        Assert.True(use.State.HasFlag(AccessibleStates.Pressed));
        Assert.Equal(RecordChoice.Use, review.GetChoices()["9999"]);
        for (int step = 1; step < 100; step++)
        {
            list.ScrollToItem(step * 7919 % 10_000);
            Assert.InRange(list.RealizedRange.Count, 1, 10);
        }
        Assert.True(last.PerformAction(AccessibleActions.ScrollIntoView));
        Assert.False(use.Bounds.IsEmpty);
        Assert.Same(use, root.GetChild(9999)!.GetChild(1));
        Assert.True(list.GetVirtualizationSnapshot().CreatedContainerCount <= 12);
        Assert.True(list.GetVirtualizationSnapshot().ReusedContainerCount > 100);
        review.ChangedOnly = true;
        Assert.Equal(AccessibilityView.Hidden, use.View);
        Assert.False(use.PerformAction(AccessibleActions.Invoke));
        Assert.Equal(RecordChoice.Use, Assert.Single(review.GetChoices()).Value);
    }

    [Fact]
    public void ReentrantInvalidationCannotPublishAnObsoleteChoice()
    {
        using var review = new RecordComparisonView { Size = new(320, 400) };
        using var surface = new SkiaControlSurface(review);
        surface.Resize(320, 400);
        review.SetRows([Field("title"), Field("date")]);
        var list = List(review);
        var field = list.GetItemContainer(0)!;
        int notifications = 0;
        review.ChoicesChanged += (_, _) =>
        {
            Assert.Empty(review.GetChoices());
            notifications++;
        };
        field.Invalidated += Replace;
        Assert.True(review.TryChoose("title", RecordChoice.Use));
        Assert.Equal(1, notifications);
        Assert.Empty(review.GetChoices());
        Assert.Single((IEnumerable<RecordComparisonRow>)list.ItemsSource!);

        void Replace(object? sender, EventArgs<System.Drawing.Rectangle> args)
        {
            field.Invalidated -= Replace;
            review.SetRows([Field("title") with { After = new RecordDisplayValue("updated") }]);
        }
    }

    [Fact]
    public void NewerSourceWinsDuringEnumerationAndDecisionHandlersMayDispose()
    {
        using var review = new RecordComparisonView();
        using var surface = new SkiaControlSurface(review);
        IEnumerable<RecordComparisonRow> Replace()
        {
            review.SetRows([Field("inner")]);
            yield return Field("obsolete");
        }
        review.SetRows(Replace());
        Assert.False(review.TryChoose("obsolete", RecordChoice.Use));
        review.ChoicesChanged += (_, _) => review.Dispose();
        Assert.True(review.TryChoose("inner", RecordChoice.Keep));
        Assert.Throws<ObjectDisposedException>(() => review.GetChoices());
    }
}
