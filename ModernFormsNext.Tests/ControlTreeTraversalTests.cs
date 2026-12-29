using ModernFormsNext.Navigation;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class ControlTreeTraversalTests
{
    [Fact]
    public void DepthFirstOrderIncludesHiddenControlsAndFollowsReordering()
    {
        using var root = new Panel();
        Assert.Empty(root.Children());
        Assert.Empty(root.Descendants());
        Assert.Null(root.FirstDescendant());
        Assert.Null(root.ClosestAncestor());
        Assert.Same(root, Assert.Single(root.Descendants<Panel>(includeSelf: true)));

        var group = root.Controls.Add(new Panel());
        var nested = group.Controls.Add(new Control());
        var save = nested.Controls.Add(new Button { Name = "save", Visible = false });
        var cancel = group.Controls.Add(new Button { Enabled = false });
        var close = root.Controls.Add(new Button());

        Assert.Equal(new Control[] { group, close }, root.Children());
        Assert.Same(close, Assert.Single(root.Children<Button>()));
        Assert.Equal(new Control[] { root, group, nested, save, cancel, close }, root.Descendants(includeSelf: true));
        Assert.Equal(new[] { save, cancel, close }, root.Descendants<Button>(includeSelf: true));
        Assert.Equal(new Control[] { nested, group, root }, save.Ancestors());
        Assert.Equal(new[] { group, root }, save.Ancestors<Panel>());
        Assert.Same(group, save.ClosestAncestor<Panel>());
        Assert.Same(root, save.ClosestAncestor<Panel>(p => p != group));
        Assert.Same(nested, save.ClosestAncestor(c => c is not Panel));
        Assert.Null(save.ClosestAncestor<Button>());
        Assert.Same(root, root.FirstDescendant<Panel>(includeSelf: true));
        Assert.Same(save, root.FirstDescendant<Button>(null));
        Assert.Same(save, root.FirstDescendant(c => c.Name == "save"));
        Assert.Same(save, Assert.Single(root.Controls.Find("save", true)));
        Assert.Same(save, root.Controls.OfType<Panel>().Single().Descendants<Button>().First());

        var visited = new List<Button>();
        Assert.Same(cancel, root.FirstDescendant<Button>(button =>
        {
            visited.Add(button);
            return button == cancel;
        }));
        Assert.Equal(new[] { save, cancel }, visited);
        close.SendToBack();
        Assert.Equal(new[] { close, save, cancel }, root.Descendants<Button>());
        close.BringToFront();
        Assert.Equal(new[] { save, cancel, close }, root.Descendants<Button>());
        root.Controls.SetChildIndex(close, 0);
        Assert.Equal(new[] { close, save, cancel }, root.Descendants<Button>());
    }

    private sealed class Leaf : Control
    {
        public int CollectionsCreated { get; private set; }

        protected override ControlCollection CreateControlsInstance()
        {
            CollectionsCreated++;
            return base.CreateControlsInstance();
        }
    }

    [Fact]
    public void ColdQueriesDoNotMaterializeChildCollectionsOnLeaves()
    {
        using var root = new Control();
        var leaves = Enumerable.Range(0, 256).Select(_ => new Leaf()).ToArray();
        foreach (var leaf in leaves)
        {
            Assert.Empty(leaf.Children());
            Assert.Empty(leaf.Descendants());
            Assert.Null(leaf.FirstDescendant());
            Assert.Equal(0, leaf.CollectionsCreated);
        }

        // Attachment itself can initialize collections for inherited command routing.
        root.Controls.AddRange(leaves);
        var before = leaves.Sum(leaf => leaf.CollectionsCreated);
        Assert.Equal(leaves, root.Descendants<Leaf>());
        Assert.Null(root.FirstDescendant<Button>());
        Assert.Equal(before, leaves.Sum(leaf => leaf.CollectionsCreated));
    }

    [Fact]
    public void ImplicitChromeAndItsContentsAreNotPublished()
    {
        using var root = new ScrollableControl();
        Assert.NotEmpty(root.Controls.GetAllControls());
        var chrome = root.Controls.AddImplicitControl(new Panel());
        var internalButton = chrome.Controls.Add(new Button());
        var authored = root.Controls.Add(new Button());
        Assert.Same(authored, Assert.Single(root.Children()));
        Assert.Same(authored, Assert.Single(root.Descendants()));
        Assert.Empty(chrome.Descendants(includeSelf: true));
        Assert.Empty(internalButton.Ancestors());
        Assert.Null(internalButton.ClosestAncestor<ScrollableControl>());
    }

    [Fact]
    public void ReusableQueriesObserveDetachReattachReparentAndDisposal()
    {
        using var left = new Panel();
        using var right = new Panel();
        var group = left.Controls.Add(new Panel());
        var item = group.Controls.Add(new Button());
        var parents = item.Ancestors();
        var buttons = left.Descendants<Button>();
        Assert.Equal(new Control[] { group, left }, parents);
        group.Parent = null;
        Assert.Empty(buttons);
        Assert.Same(group, Assert.Single(parents));
        Assert.Same(item, group.FirstDescendant<Button>());
        left.Controls.Add(group);
        Assert.Same(item, Assert.Single(buttons));
        right.Controls.Add(group);
        Assert.Empty(buttons);
        Assert.Equal(new Control[] { group, right }, parents);
        group.Dispose();
        Assert.Empty(parents);
        Assert.Empty(right.Descendants());
        Assert.Empty(group.Children());
        Assert.Null(group.FirstDescendant(includeSelf: true));
        Assert.Null(item.ClosestAncestor());
    }

    [Fact]
    public void EditingAnActiveListInvalidatesItButUnvisitedListsAreReadLive()
    {
        using var root = new Panel();
        var group = root.Controls.Add(new Panel());
        root.Controls.Add(new Button());
        using var walk = root.Descendants().GetEnumerator();
        Assert.True(walk.MoveNext());
        Assert.Same(group, walk.Current);
        var late = group.Controls.Add(new Label());
        Assert.True(walk.MoveNext());
        Assert.Same(late, walk.Current);
        root.Controls.SetChildIndex(group, 1);
        Assert.Throws<InvalidOperationException>(() => walk.MoveNext());

        using var direct = root.Children().GetEnumerator();
        Assert.True(direct.MoveNext());
        root.Controls.Add(new Control());
        Assert.Throws<InvalidOperationException>(() => direct.MoveNext());
    }

    [Fact]
    public void AncestorIteratorReadsTheNextLinkWhenResumed()
    {
        using var left = new Panel();
        using var right = new Panel();
        var group = left.Controls.Add(new Panel());
        var item = group.Controls.Add(new Button());
        using var walk = item.Ancestors().GetEnumerator();
        Assert.True(walk.MoveNext());
        Assert.Same(group, walk.Current);
        group.Parent = right;
        Assert.True(walk.MoveNext());
        Assert.Same(right, walk.Current);
        Assert.False(walk.MoveNext());
    }

    [Fact]
    public void NullRootsFailBeforeEnumeration()
    {
        Control missing = null!;
        Assert.Throws<ArgumentNullException>(() => missing.Children());
        Assert.Throws<ArgumentNullException>(() => missing.Descendants<Button>());
        Assert.Throws<ArgumentNullException>(() => missing.FirstDescendant());
        Assert.Throws<ArgumentNullException>(() => missing.Ancestors());
        Assert.Throws<ArgumentNullException>(() => missing.ClosestAncestor<Panel>());
    }

    [Fact]
    public void QueriesAndDeferredIterationRequireTheOwningThread()
    {
        using var root = new Panel();
        var child = root.Controls.Add(new Button());
        using var walk = root.Descendants().GetEnumerator();
        Exception? lookup = null, iteration = null;
        var worker = new Thread(() =>
        {
            lookup = Record.Exception(() => child.ClosestAncestor());
            iteration = Record.Exception(() => walk.MoveNext());
        });
        worker.Start();
        worker.Join();
        Assert.IsType<InvalidOperationException>(lookup);
        Assert.IsType<InvalidOperationException>(iteration);
    }

    [Fact]
    public void NestedSearchAndEarlyExitKeepIndependentSiblingContinuations()
    {
        using var root = new Panel();
        Control owner = root;
        var expected = new List<Button>();
        for (int i = 0; i < 40; i++)
        {
            var next = owner.Controls.Add(new Control());
            expected.Insert(0, owner.Controls.Add(new Button()));
            owner = next;
        }

        using var walk = root.Descendants<Button>().GetEnumerator();
        Assert.True(walk.MoveNext());
        Assert.Same(expected[0], walk.Current);
        Assert.Throws<FormatException>(() => root.FirstDescendant<Button>(_ => throw new FormatException()));
        Assert.Same(expected[0], root.FirstDescendant<Button>());
        for (int i = 1; i < expected.Count; i++)
        {
            Assert.True(walk.MoveNext());
            Assert.Same(expected[i], walk.Current);
        }
        Assert.False(walk.MoveNext());
    }

    [Fact]
    public void DeepChainTraversesInBothDirectionsWithoutRecursion()
    {
        const int depth = 1024;
        using var root = new Control();
        Control leaf = root;
        try
        {
            for (var i = 0; i < depth; i++)
            {
                leaf.SuspendLayout();
                leaf = leaf.Controls.Add(new Control { Visible = false });
            }
            Assert.Equal(depth, root.Descendants().Count());
            Assert.Equal(depth, leaf.Ancestors().Count());
            Assert.Same(leaf, root.FirstDescendant(c => c == leaf));
            Assert.Same(root, leaf.ClosestAncestor(c => c == root));
        }
        finally
        {
            // Isolate traversal from recursive resource cleanup in Control.Dispose.
            while (leaf.Parent is { } parent)
            {
                leaf.Parent = null;
                leaf.Dispose();
                leaf = parent;
                leaf.ResumeLayout(false);
            }
        }
    }
}
