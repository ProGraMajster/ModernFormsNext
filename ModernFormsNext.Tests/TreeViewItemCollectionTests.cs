using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TreeViewItemCollectionTests
{
    [Fact]
    public void AddRangeDefersLayoutUntilBothChildrenAreAttached()
    {
        using var tree = new TreeView();
        var parent = tree.Items.Add("Projects");
        var first = new TreeViewItem("Client");
        var second = new TreeViewItem("Server");
        var counts = new List<int>();
        tree.Layout += (_, _) => counts.Add(parent.Items.Count);

        IEnumerable<TreeViewItem> Children()
        {
            yield return first;
            tree.PerformLayout();
            yield return second;
        }

        parent.Items.AddRange(Children());

        Assert.Equal(2, Assert.Single(counts));
        Assert.Same(first, parent.Items[0]);
        Assert.Same(second, parent.Items[1]);
        Assert.Same(parent, second.Parent);
    }

    [Fact]
    public void AddRangeKeepsPrefixAndAllowsLayoutAfterIteratorFailure()
    {
        using var tree = new TreeView();
        var first = new TreeViewItem("Client");
        var failure = new InvalidOperationException();
        int layouts = 0;
        tree.Layout += (_, _) => layouts++;

        Assert.Same(failure, Record.Exception(() => tree.Items.AddRange(FailAfter(first, failure))));
        Assert.Same(first, Assert.Single(tree.Items));
        Assert.Same(tree, first.TreeView);
        int before = layouts;
        tree.PerformLayout();
        Assert.Equal(before + 1, layouts);
    }

    [Fact]
    public void AddRangeRejectsNullBeforeSuspendingLayout()
    {
        using var tree = new TreeView();
        var error = Assert.Throws<ArgumentNullException>(() => tree.Items.AddRange(null!));
        Assert.Equal("children", error.ParamName);
        Assert.False(tree.IsLayoutSuspended);
        Assert.Empty(tree.Items);
    }

    [Fact]
    public void FailedAddRangeLeavesOuterSuspensionToCaller()
    {
        using var tree = new TreeView();
        var failure = new InvalidOperationException();
        int layouts = 0;
        tree.Layout += (_, _) => layouts++;
        tree.SuspendLayout();
        try
        {
            Assert.Same(failure, Record.Exception(() =>
                tree.Items.AddRange(FailAfter(new TreeViewItem("Client"), failure))));
            tree.PerformLayout();
            Assert.Equal(0, layouts);
        }
        finally
        {
            tree.ResumeLayout();
        }
        Assert.Equal(1, layouts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResumeFailurePropagatesOnlyWhenEnumerationSucceeded(bool failEnumeration)
    {
        using var tree = new TreeView();
        var sourceFailure = new InvalidOperationException();
        var layoutFailure = new InvalidOperationException();
        int layouts = 0;
        tree.Layout += (_, _) =>
        {
            if (++layouts == 1)
                throw layoutFailure;
        };

        IEnumerable<TreeViewItem> Children()
        {
            yield return new TreeViewItem("Client");
            tree.PerformLayout();
            if (failEnumeration)
                throw sourceFailure;
        }

        var error = Record.Exception(() => tree.Items.AddRange(Children()));
        Assert.Same(failEnumeration ? sourceFailure : layoutFailure, error);
        Assert.Equal(1, layouts);
        tree.PerformLayout();
        Assert.Equal(2, layouts);
    }

    private static IEnumerable<TreeViewItem> FailAfter(TreeViewItem first, Exception failure)
    {
        yield return first;
        throw failure;
    }
}
