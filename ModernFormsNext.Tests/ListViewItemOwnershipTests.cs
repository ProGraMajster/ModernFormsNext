using System.Collections.Specialized;
using ModernFormsNext.Accessibility;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class ListViewItemOwnershipTests
{
    [Theory]
    [InlineData(false, "Add")]
    [InlineData(true, "Add")]
    [InlineData(false, "Insert")]
    [InlineData(true, "Insert")]
    [InlineData(false, "Replace")]
    [InlineData(true, "Replace")]
    public void RejectsForeignItemBeforeChangingEitherList(bool virtualize, string operation)
    {
        using var source = new ListView { Name = "Inbox", VirtualizationEnabled = virtualize };
        using var target = new ListView { Name = "Archive", VirtualizationEnabled = virtualize };
        var item = source.Items.Add("Report");
        var existing = target.Items.Add("Report");
        item.Selected = existing.Selected = true;
        var container = target.GetItemContainer(0);
        int changes = 0;
        source.Items.CollectionChanged += (_, _) => changes++;
        target.Items.CollectionChanged += (_, _) => changes++;
        source.SelectedIndexChanged += (_, _) => changes++;
        target.SelectedIndexChanged += (_, _) => changes++;

        Assert.Throws<ArgumentException>(() =>
        {
            switch (operation)
            {
                case "Add": target.Items.Add(item); break;
                case "Insert": target.Items.Insert(0, item); break;
                case "Replace": target.Items[0] = item; break;
                default: throw new InvalidOperationException();
            }
        });

        Assert.Equal(0, changes);
        Assert.Same(item, Assert.Single(source.Items));
        Assert.Same(existing, Assert.Single(target.Items));
        Assert.Same(source, item.Parent);
        Assert.Same(target, existing.Parent);
        Assert.Same(item, source.SelectedItem);
        Assert.Same(existing, target.SelectedItem);
        if (virtualize)
        {
            Assert.NotNull(container);
            Assert.Same(container, target.GetItemContainer(0));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SameSlotIsStableAndInvalidEditsDoNotDetachItems(bool virtualize)
    {
        using var view = new ListView { Name = "Inbox", VirtualizationEnabled = virtualize };
        var first = view.Items.Add("Same");
        var second = view.Items.Add("Same");
        first.Selected = true;
        var detached = new ListViewItem();
        var changes = new List<NotifyCollectionChangedAction>();
        view.Items.CollectionChanged += (_, e) => changes.Add(e.Action);

        view.Items[0] = first;
        Assert.Empty(changes);
        Assert.Throws<ArgumentException>(() => view.Items.Add(first));
        Assert.Throws<ArgumentException>(() => view.Items.Insert(1, first));
        Assert.Throws<ArgumentException>(() => { view.Items[1] = first; });
        Assert.Throws<ArgumentNullException>(() => view.Items.Insert(0, null!));
        Assert.Throws<ArgumentNullException>(() => { view.Items[0] = null!; });
        Assert.Throws<ArgumentOutOfRangeException>(() => view.Items.Insert(3, detached));
        Assert.Throws<ArgumentOutOfRangeException>(() => { view.Items[-1] = detached; });
        Assert.Empty(changes);
        Assert.Null(detached.Parent);
        Assert.Same(view, first.Parent);
        Assert.Same(view, second.Parent);
        Assert.Same(first, view.SelectedItem);
        Assert.Same(second, view.Items[1]);

        view.Items.Move(0, 1);
        Assert.Same(first, view.Items[1]);
        Assert.Same(first, view.SelectedItem);
        view.Items[1] = detached;
        Assert.Null(first.Parent);
        Assert.Same(view, detached.Parent);
        Assert.Equal(new[] { NotifyCollectionChangedAction.Move, NotifyCollectionChangedAction.Replace }, changes);
        view.Items.Add(first);
        Assert.Same(view, first.Parent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveAndClearRouteTextAndSelectionOnlyToTheCurrentOwner(bool virtualize)
    {
        using var root = new VisibleRoot();
        var inbox = root.Controls.Add(new ListView { Name = "Inbox", VirtualizationEnabled = virtualize });
        var archive = root.Controls.Add(new ListView { Name = "Archive", VirtualizationEnabled = virtualize });
        root.ShowChildren();
        var item = inbox.Items.Add("Report");
        Assert.True(inbox.Items.Remove(item));
        Assert.Null(item.Parent);
        archive.Items.Add(item);
        Assert.False(inbox.Items.Remove(item));
        var inboxEvents = new List<AccessibleEvents>();
        var archiveEvents = new List<AccessibleEvents>();
        inbox.AccessibilityObject.ClientNotification += (_, e) => inboxEvents.Add(e.EventId);
        archive.AccessibilityObject.ClientNotification += (_, e) => archiveEvents.Add(e.EventId);
        int inboxPaints = 0, archivePaints = 0;
        inbox.Invalidated += (_, _) => inboxPaints++;
        archive.Invalidated += (_, _) => archivePaints++;

        item.Text = "Filed";
        Assert.Contains(AccessibleEvents.NameChange, archiveEvents);
        Assert.True(archivePaints > 0);
        archivePaints = 0;
        item.Selected = true;
        Assert.True(archivePaints > 0);
        Assert.Contains(AccessibleEvents.Selection, archiveEvents);
        Assert.Empty(inboxEvents);
        Assert.Equal(0, inboxPaints);
        Assert.Same(item, archive.SelectedItem);
        Assert.Null(inbox.SelectedItem);

        archive.Items.Clear();
        Assert.Null(item.Parent);
        Assert.Null(archive.SelectedItem);
        archiveEvents.Clear();
        inboxPaints = archivePaints = 0;
        item.Text = "Detached";
        item.Selected = false;
        item.Selected = true;
        Assert.Equal(0, inboxPaints);
        Assert.Equal(0, archivePaints);

        inbox.Items.Add(item);
        Assert.Same(inbox, item.Parent);
        Assert.Same(item, inbox.SelectedItem);
        inboxPaints = 0;
        item.Text = "Returned";
        Assert.True(inboxPaints > 0);
        inboxPaints = 0;
        item.Selected = false;
        Assert.True(inboxPaints > 0);
        Assert.Null(inbox.SelectedItem);
        Assert.Contains(AccessibleEvents.NameChange, inboxEvents);
        Assert.Contains(AccessibleEvents.SelectionRemove, inboxEvents);
        Assert.Empty(archiveEvents);
        Assert.Equal(0, archivePaints);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollectionCallbackCanRemoveAndRehomeTheCommittedItem(bool replace)
    {
        using var source = new ListView { Name = "Inbox", VirtualizationEnabled = true };
        using var target = new ListView { Name = "Archive", VirtualizationEnabled = true };
        var notifications = new List<AccessibleEvents>();
        source.AccessibilityObject.ClientNotification += (_, e) => notifications.Add(e.EventId);
        var old = source.Items.Add("Old");
        var item = new ListViewItem { Text = "New", Selected = true };
        source.Items.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Remove) return;
            Assert.Same(source, item.Parent);
            if (replace) Assert.Null(old.Parent);
            Assert.True(source.Items.Remove(item));
            target.Items.Add(item);
        };

        if (replace) source.Items[0] = item;
        else source.Items.Add(item);

        Assert.DoesNotContain(AccessibleEvents.Selection, notifications);
        Assert.DoesNotContain(item, source.Items);
        Assert.Null(source.SelectedItem);
        Assert.Same(target, item.Parent);
        Assert.Same(item, Assert.Single(target.Items));
        Assert.Same(item, target.SelectedItem);
    }

    [Fact]
    public void RetiringVirtualContainerCannotClearTheNewOwnersSelectionOrBounds()
    {
        using var root = new VisibleRoot();
        var inbox = root.Controls.Add(new MovingList { Name = "Inbox", VirtualizationEnabled = true });
        var archive = root.Controls.Add(new ListView { Name = "Archive", VirtualizationEnabled = true });
        root.ShowChildren();
        var item = inbox.Items.Add("Report");
        item.Selected = true;
        Assert.NotNull(inbox.GetItemContainer(0));
        inbox.Retiring = row =>
        {
            Assert.Null(row.Parent);
            archive.Items.Add(row);
            archive.PerformLayout();
            Assert.False(row.Bounds.IsEmpty);
        };

        inbox.Items.RemoveAt(0);

        Assert.Null(inbox.SelectedItem);
        Assert.Same(archive, item.Parent);
        Assert.Same(item, archive.SelectedItem);
        Assert.True(item.Selected);
        Assert.False(item.Bounds.IsEmpty);
    }

    private sealed class MovingList : ListView
    {
        internal Action<ListViewItem>? Retiring { get; set; }

        protected override void ClearItemContainer(Control container, object? item, int index)
        {
            if (item is ListViewItem row) Retiring?.Invoke(row);
            base.ClearItemContainer(container, item, index);
        }
    }

    private sealed class VisibleRoot : Control
    {
        public override bool Visible { get => true; set => base.Visible = value; }
        internal void ShowChildren() => OnVisibleChanged(EventArgs.Empty);
    }
}
