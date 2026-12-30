using Xunit;

namespace ModernFormsNext.Tests;

public sealed class QuerySelectionTests
{
    [Fact]
    public void VirtualSourceDoesNoWorkForAllAndOnlyReadsRequestedPages()
    {
        const int size = 125_000;
        int reads = 0;
        IEnumerable<QuerySelectionRow> Load(int start)
        {
            for (int i = start; i < start + 25; i++)
            {
                reads++;
                yield return new($"id-{i}", i % 5 != 0);
            }
        }

        var model = new QuerySelection("open", "r1", 100_000);
        model.SelectAllMatching(model.Current);
        var review = model.Current;
        Assert.Equal(0, reads);
        Assert.Empty(review.Keys);
        Assert.Equal(100_000L, review.SelectedCount);
        model.SetPage(review, Load(0), false);
        Assert.Equal(25, reads);
        Assert.Equal(20, model.Current.Keys.Count);
        Assert.Equal(99_980L, model.Current.SelectedCount);
        Assert.Equal(new QuerySelectionPage(20, 20), model.ProjectPage(model.Current, Load(size - 25)));
        Assert.Equal(50, reads);
        Assert.Equal(new QuerySelectionPage(20, 12), model.ProjectPage(model.Current, Load(15)));
        Assert.Equal(75, reads);
        Assert.Equal(new QuerySelectionPage(20, 0), model.ProjectPage(model.Current, Load(0)));
        Assert.Equal(100, reads);
        Assert.Empty(review.Keys);
    }

    [Fact]
    public void OverlappingPagesAgreeWithMaterializedEligibleSetThroughModeChanges()
    {
        string[] universe = ["A", "a", "B", "C", "D", "E"];
        var oracle = new HashSet<string>();
        var model = new QuerySelection("active", "7", universe.Length);
        var random = new Random(611);
        for (int step = 0; step < 150; step++)
        {
            var keys = universe.Where(_ => random.Next(2) == 1).ToArray();
            QuerySelectionRow[] rows = [.. keys.Select(k => new QuerySelectionRow(k, true)), new("disabled")];
            if (step % 30 == 10)
            {
                model.SelectAllMatching(model.Current);
                oracle.UnionWith(universe);
            }
            else if (step % 30 == 20)
            {
                model.Clear(model.Current);
                oracle.Clear();
            }
            else
            {
                bool select = random.Next(2) == 0;
                model.SetPage(model.Current, rows, select);
                foreach (string key in keys)
                {
                    if (select) oracle.Add(key);
                    else oracle.Remove(key);
                }
            }

            var snapshot = model.Current;
            Assert.Equal((long)oracle.Count, snapshot.SelectedCount);
            Assert.False(model.IsSelected(snapshot, new("disabled")));
            foreach (string key in universe)
                Assert.Equal(oracle.Contains(key), model.IsSelected(snapshot, new(key, true)));
            var projection = model.ProjectPage(snapshot, rows);
            Assert.Equal(keys.Length, projection.EligibleCount);
            Assert.Equal(keys.Intersect(oracle).Count(), projection.SelectedCount);
            Assert.Equal(!keys.Any(oracle.Contains) ? CheckState.Unchecked :
                keys.All(oracle.Contains) ? CheckState.Checked : CheckState.Indeterminate, projection.State);
        }
    }

    [Fact]
    public void UnknownTotalAndUnconfirmedRowsNeverBecomeAnExplicitWholeQuery()
    {
        var model = new QuerySelection("pending", "v1");
        QuerySelectionRow[] rows = [new("A", true), new("a", true), new("pending")];
        model.SetPage(model.Current, rows, true);
        rows[0] = new("replacement", true);
        Assert.Equal(2L, model.Current.SelectedCount);
        Assert.True(model.IsSelected(model.Current, new("A", true)));
        Assert.False(model.IsSelected(model.Current, rows[0]));
        Assert.False(model.Current.AllMatching);
        model.SelectAllMatching(model.Current);
        model.SetPage(model.Current, rows, false);
        Assert.Null(model.Current.SelectedCount);
        Assert.DoesNotContain("pending", model.Current.Keys);
        Assert.False(model.IsSelected(model.Current, new("pending")));
        Assert.Equal(CheckState.Unchecked, model.ProjectPage(model.Current, [new("pending")]).State);
        model.Reset(model.Current, "pending", "v2", 0);
        model.SelectAllMatching(model.Current);
        Assert.Equal(0L, model.Current.SelectedCount);
        Assert.Throws<ArgumentException>(() => model.ProjectPage(model.Current, [new("X", true)]));
        Assert.Throws<ArgumentException>(() => model.IsSelected(model.Current, new("X", true)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InvalidPagesAndIteratorFailuresAreAtomic(bool all)
    {
        var model = new QuerySelection("q", "r", 2);
        if (all) model.SelectAllMatching(model.Current);
        model.SetPage(model.Current, [new("x", true)], !all);
        var before = model.Current;
        int events = 0;
        model.Changed += (_, _) => events++;
        QuerySelectionRow[][] invalid =
        [
            [new("y", true), new("y")],
            [new("y", true), new("y", true)],
            [new("y", true), new(" ")],
            [new("y", true), new("z", true)]
        ];
        foreach (var page in invalid)
        {
            Assert.Throws<ArgumentException>(() => model.SetPage(before, page, !all));
            Assert.Throws<ArgumentException>(() => model.ProjectPage(before, page));
        }
        Assert.Throws<ArgumentNullException>(() => model.SetPage(before, [default], true));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Reset(before, "q", "s", -1));
        Assert.Throws<ArgumentException>(() => model.Reset(before, "q", " "));
        Assert.Throws<IOException>(() => model.SetPage(before, Broken(), !all));
        Assert.Same(before, model.Current);
        Assert.Equal(0, events);

        static IEnumerable<QuerySelectionRow> Broken()
        {
            yield return new("y", true);
            throw new IOException();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RevisionChangedByIteratorWinsAndOldReviewRemainsPinned(bool write)
    {
        var model = new QuerySelection("open", "r1", 10);
        model.SelectAllMatching(model.Current);
        model.SetPage(model.Current, [new("A", true)], false);
        var old = model.Current;
        IEnumerable<QuerySelectionRow> LatePage()
        {
            try { yield return new("B", true); }
            finally { model.Reset(old, "open", "r2", 12); }
        }

        if (write)
            Assert.Throws<InvalidOperationException>(() => model.SetPage(old, LatePage(), false));
        else
            Assert.Throws<InvalidOperationException>(() => model.ProjectPage(old, LatePage()));
        Assert.Equal("r2", model.Current.Revision);
        Assert.False(model.Current.AllMatching);
        Assert.Equal(0L, model.Current.SelectedCount);
        model.Reset(model.Current, "closed", "r1", 50);
        Assert.Throws<InvalidOperationException>(() => model.SelectAllMatching(old));
        Assert.Throws<InvalidOperationException>(() => model.SetPage(old, [new("A", true)], true));
        Assert.Throws<InvalidOperationException>(() => model.ProjectPage(old, []));
        Assert.Throws<InvalidOperationException>(() => model.IsSelected(old, new("new-result", true)));
        Assert.Equal(("open", "r1"), (old.Query, old.Revision));
        Assert.Equal("A", Assert.Single(old.Keys));
        Assert.Equal(9L, old.SelectedCount);
        Assert.Equal(0L, model.Current.SelectedCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExactTotalArrivesWithoutReloadingOrReplacingMembership(bool all)
    {
        int reads = 0;
        IEnumerable<QuerySelectionRow> Page()
        {
            reads++;
            yield return new("A", true);
            reads++;
            yield return new("B", true);
        }

        var model = new QuerySelection("q", "r");
        if (all) model.SelectAllMatching(model.Current);
        model.SetPage(model.Current, Page(), !all);
        var unknown = model.Current;
        var events = new List<QuerySelectionSnapshot>();
        model.Changed += (_, snapshot) =>
        {
            Assert.Same(snapshot, model.Current);
            events.Add(snapshot);
            Assert.Throws<InvalidOperationException>(() => model.ResolveEligibleTotal(snapshot, 7));
        };
        Assert.Throws<ArgumentOutOfRangeException>(() => model.ResolveEligibleTotal(unknown, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.ResolveEligibleTotal(unknown, 1));
        Assert.Throws<InvalidOperationException>(() => model.ResolveEligibleTotal(new QuerySelection("q", "r").Current, 7));
        Assert.Empty(events);
        model.ResolveEligibleTotal(unknown, 7);
        var known = model.Current;
        Assert.Same(known, Assert.Single(events));
        Assert.Equal(unknown.Version + 1, known.Version);
        Assert.Equal(("q", "r", all), (known.Query, known.Revision, known.AllMatching));
        Assert.Same(unknown.Keys, known.Keys);
        Assert.Equal(7L, known.EligibleTotal);
        Assert.Equal(all ? 5L : 2L, known.SelectedCount);
        Assert.Null(unknown.EligibleTotal);
        Assert.Equal(all ? (long?)null : 2L, unknown.SelectedCount);
        model.ResolveEligibleTotal(known, 7);
        Assert.Throws<InvalidOperationException>(() => model.ResolveEligibleTotal(known, 8));
        Assert.Throws<InvalidOperationException>(() => model.ResolveEligibleTotal(unknown, 7));
        Assert.Same(known, model.Current);
        Assert.Single(events);
        model.Reset(known, "q", "r2");
        Assert.Throws<InvalidOperationException>(() => model.ResolveEligibleTotal(known, 7));
        model.SelectAllMatching(model.Current);
        model.ResolveEligibleTotal(model.Current, 0);
        Assert.Equal(0L, model.Current.SelectedCount);
        Assert.Equal(Enumerable.Range(1, 4).Select(i => unknown.Version + i), events.Select(e => e.Version));
        Assert.Equal(2, reads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StaleIteratorStopsBeforeRequestingAnotherRowAndStillDisposes(bool write)
    {
        var model = new QuerySelection("q", "r1");
        var initial = model.Current;
        bool disposed = false;
        IEnumerable<QuerySelectionRow> Page()
        {
            try
            {
                yield return new("A", true);
                model.Reset(initial, "q", "r2");
                yield return new("B", true);
                throw new IOException("The stale page was advanced again.");
            }
            finally { disposed = true; }
        }

        if (write)
            Assert.Throws<InvalidOperationException>(() => model.SetPage(initial, Page(), true));
        else
            Assert.Throws<InvalidOperationException>(() => model.ProjectPage(initial, Page()));
        Assert.True(disposed);
        Assert.Equal("r2", model.Current.Revision);
        Assert.Empty(model.Current.Keys);
        Assert.Equal(1L, model.Current.Version);
    }

    [Fact]
    public void ObserversSeeOneCommittedVersionAndCannotOverwriteOrReorderIt()
    {
        var model = new QuerySelection("q", "r");
        var initial = model.Current;
        var versions = new List<long>();
        model.Changed += (_, snapshot) =>
        {
            Assert.Same(snapshot, model.Current);
            Assert.Throws<InvalidOperationException>(() => model.Reset(snapshot, "other", "1"));
            Assert.Equal(0, model.ProjectPage(snapshot, []).SelectedCount);
        };
        model.Changed += (_, snapshot) => versions.Add(snapshot.Version);
        model.Clear(initial);
        model.SelectAllMatching(initial);
        model.SelectAllMatching(model.Current);
        model.SetPage(model.Current, [new("A", true)], true);
        model.Reset(model.Current, "q", "r");
        Assert.Throws<InvalidOperationException>(() => model.Clear(initial));
        Assert.Throws<InvalidOperationException>(() => model.Clear(new QuerySelection("q", "r").Current));
        model.Changed += Fail;
        Assert.Throws<IOException>(() => model.SelectAllMatching(model.Current));
        Assert.True(model.Current.AllMatching);
        model.Changed -= Fail;
        model.Clear(model.Current);
        Assert.Equal([1L, 2L, 3L, 4L], versions);

        static void Fail(object? sender, QuerySelectionSnapshot snapshot) => throw new IOException();
    }
}
