using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Drawing;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class TableTrackConstraintTests
{
    private sealed class Root : TableLayoutPanel
    {
        public override bool Visible { get => true; set { } }
    }

    [Theory]
    [InlineData(250, 60, 50, 140)]
    [InlineData(135, 55, 50, 30)]
    [InlineData(60, 20, 50, 30)]
    [InlineData(400, 60, 50, 150)]
    public void MixedTracksRespectContentFixedWeightAndOverflow(int width, int auto, int fixedWidth, int percent)
    {
        using var table = new Root { Width = width, ColumnCount = 3, RowCount = 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize, 17, 20, 60));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80, 0, 50));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 3, 30, 150));
        table.Controls.Add(new Control { Width = 90, Margin = Padding.Empty }, 0, 0);
        table.PerformLayout();
        Assert.Equal(new[] { auto, fixedWidth, percent }, table.GetColumnWidths());
        Assert.Equal(new[] { 17f, 80, 3 }, table.ColumnStyles.Cast<ColumnStyle>().Select(x => x.Width));
    }

    [Fact]
    public void WeightRedistributionFreezesOnlyTheBindingSideAndReversesOnResize()
    {
        using var table = new Root { Width = 300, ColumnCount = 3, RowCount = 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1, 120, null));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1, 0, 30));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1));
        table.PerformLayout();
        Assert.Equal(new[] { 135, 30, 135 }, table.GetColumnWidths());
        table.Width = 211;
        Assert.Equal(new[] { 120, 30, 61 }, table.GetColumnWidths());
        table.Width = 301;
        Assert.Equal(new[] { 135, 30, 136 }, table.GetColumnWidths());
    }

    [Fact]
    public void ResetRestoresLegacyFinalExpansionAndDetachedStyleDoesNotInvalidate()
    {
        using var table = new Root { Width = 201, ColumnCount = 2, RowCount = 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50));
        var last = new ColumnStyle(SizeType.Absolute, 20);
        table.ColumnStyles.Add(last);
        table.PerformLayout();
        Assert.Equal(new[] { 50, 151 }, table.GetColumnWidths());
        int layouts = 0;
        table.Layout += (_, _) => layouts++;
        last.MaxWidth = 15.5f;
        last.MaxWidth = 15.5f;
        Assert.Equal(1, layouts);
        Assert.Equal(new[] { 50, 16 }, table.GetColumnWidths());
        TypeDescriptor.GetProperties(last)["MaxWidth"]!.ResetValue(last);
        Assert.Equal(2, layouts);
        Assert.Equal(new[] { 50, 151 }, table.GetColumnWidths());
        table.ColumnStyles[1] = new ColumnStyle();
        int before = layouts;
        last.MinWidth = 5;
        Assert.Equal(before, layouts);
    }

    [Fact]
    public void ValidationAndDescriptorRoundTripPreserveEvenIgnoredDeclarations()
    {
        var row = new RowStyle(SizeType.AutoSize, 11, 3, 7);
        var col = new ColumnStyle();
        Assert.Null(col.MaxWidth);
        Assert.Equal(0, col.MinWidth);
        foreach (float invalid in new[] { -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => row.MinHeight = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => row.MaxHeight = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => col.MinWidth = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => col.MaxWidth = invalid);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => row.MinHeight = 8);
        Assert.Throws<ArgumentOutOfRangeException>(() => row.MaxHeight = 2);
        var descriptor = Assert.IsType<InstanceDescriptor>(TypeDescriptor.GetConverter(row).ConvertTo(row, typeof(InstanceDescriptor)));
        var copy = Assert.IsType<RowStyle>(descriptor.Invoke());
        Assert.Equal((11f, 3f, (float?)7), (copy.Height, copy.MinHeight, copy.MaxHeight));
        col.MaxWidth = 0;
        col.MaxWidth = null;
        col.MinWidth = float.MaxValue;
        Assert.Equal(float.MaxValue, col.MinWidth);
    }

    [Fact]
    public void SpanningContentRedistributesThroughCapAndIncludesInteriorBorderOnce()
    {
        using var table = new Root { ColumnCount = 2, RowCount = 2, Padding = new Padding(4), Size = new Size(110, 60) };
        table.LayoutSettings.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
        table.ColumnStyles.Add(new ColumnStyle { MaxWidth = 20 });
        table.ColumnStyles.Add(new ColumnStyle { MaxWidth = 80 });
        table.RowStyles.Add(new RowStyle { MaxHeight = 10 });
        table.RowStyles.Add(new RowStyle { MaxHeight = 30 });
        var child = new Control { Size = new Size(99, 40), Dock = DockStyle.Fill, Margin = Padding.Empty };
        table.Controls.Add(child, 0, 0);
        table.SetColumnSpan(child, 2);
        table.SetRowSpan(child, 2);
        table.PerformLayout();
        Assert.Equal(new Size(109, 50), table.PreferredSize);
        Assert.Equal(new[] { 21, 80 }, table.GetColumnWidths());
        Assert.Equal(new[] { 11, 31 }, table.GetRowHeights());
        Assert.Equal(new Size(100, 41), child.Size);
        table.RightToLeft = RightToLeft.Yes;
        Assert.Same(child, table.GetControlFromPosition(1, 1));
        Assert.Equal(new Size(100, 41), child.Size);
    }

    private sealed class WrapProbe : Control
    {
        public override Size GetPreferredSize(Size proposal)
        {
            var table = (TableLayoutPanel)Parent!;
            Assert.Equal(200, table.ColumnStyles[0].Width);
            _ = table.PreferredSize;
            return new Size(120, proposal.Width is > 0 and <= 50 ? 48 : 24);
        }
    }

    [Fact]
    public void NestedAutoSizeMeasuresRowsAtFinalWidthWithoutChangingLiveDeclaration()
    {
        using var outer = new Root { ColumnCount = 1, RowCount = 1 };
        outer.ColumnStyles.Add(new ColumnStyle { MinWidth = 1 });
        var inner = new TableLayoutPanel { ColumnCount = 1, RowCount = 1, AutoSize = true, Margin = Padding.Empty };
        outer.Controls.Add(inner, 0, 0);
        inner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200, 0, 50));
        inner.Controls.Add(new WrapProbe { AutoSize = true, Margin = Padding.Empty }, 0, 0);
        Assert.Equal(new Size(50, 48), outer.PreferredSize);
        inner.ColumnStyles[0].MaxWidth = 80;
        Assert.Equal(new Size(80, 24), outer.PreferredSize);
    }

    [Fact]
    public void LateBoundChangeDuringPlacementSettlesWithinTheSameLayout()
    {
        using var table = new Root { Width = 300, ColumnCount = 2, RowCount = 1 };
        var first = new ColumnStyle(SizeType.Percent, 1, 0, 100);
        table.ColumnStyles.Add(first);
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1));
        var child = new Control { Dock = DockStyle.Fill, Margin = Padding.Empty };
        table.Controls.Add(child, 0, 0);
        int layouts = 0;
        table.Layout += (_, _) => layouts++;
        child.SizeChanged += (_, _) => first.MaxWidth = 50;
        first.MaxWidth = 120;
        Assert.Equal(1, layouts);
        Assert.Equal(50, child.Width);
        Assert.Equal(new[] { 50, 250 }, table.GetColumnWidths());
    }

    [Fact]
    public void FiniteProposalCapsWeightedPreferredSpanBeforeMeasuringWrappedHeight()
    {
        using var table = new Root { ColumnCount = 2, RowCount = 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1, 0, 40));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1, 0, 100));
        var child = new SpanProbe { AutoSize = true, Margin = new Padding(2) };
        table.Controls.Add(child, 0, 0);
        table.SetColumnSpan(child, 2);
        Assert.Equal(new Size(120, 24), table.PreferredSize);
        Assert.Equal(new Size(80, 44), table.GetPreferredSize(new Size(80, 0)));
        Assert.Equal(new Size(120, 24), table.PreferredSize);
    }

    private sealed class SpanProbe : Control
    {
        public override Size GetPreferredSize(Size proposal) => new(116, proposal.Width is > 0 and <= 76 ? 40 : 20);
    }

    [Fact]
    public void FixedRowSpanUsesClampedHeightsAndMarginsForWidth()
    {
        using var table = new Root { ColumnCount = 1, RowCount = 2 };
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 80, 0, 20));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 10, 30, null));
        var child = new HeightProbe { AutoSize = true, Margin = new Padding(2) };
        table.Controls.Add(child, 0, 0);
        table.SetRowSpan(child, 2);
        Assert.Equal(new Size(94, 50), table.PreferredSize);
    }

    private sealed class HeightProbe : Control
    {
        public override Size GetPreferredSize(Size proposal) => new(proposal.Height == 46 ? 90 : 200, 1);
    }

    [Fact]
    public void ZeroWeightAndHugeMinimaStayNonnegativeAndPreserveDeclarations()
    {
        using var table = new Root { ColumnCount = 4, RowCount = 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 0, 0, 0));
        for (int i = 1; i < 4; i++)
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1, float.MaxValue, null));
        table.PerformLayout();
        Assert.Equal(0, table.GetColumnWidths()[0]);
        Assert.All(table.GetColumnWidths().Skip(1), width => Assert.Equal(int.MaxValue / 2, width));
        Assert.Equal(int.MaxValue / 2, table.PreferredSize.Width);
        Assert.Equal(float.MaxValue, table.ColumnStyles[1].MinWidth);
    }

    [Fact]
    public void IndependentPiecewiseOracleAcrossEveryPixelOfMixedWeightRange()
    {
        using var table = new Root { ColumnCount = 4, RowCount = 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 10));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 2, 0, 40));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1, 30, null));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 1));
        // After the fixed ten, a 30 floor binds until the free tracks reach
        // 40 and 20. The cap then holds until both equal tracks reach 30.
        for (int available = 0; available <= 300; available++)
        {
            table.Width = available + 10;
            int first = available <= 30 ? 0 : available < 90 ? (available - 30) * 2 / 3 : 40;
            int second = available <= 100 ? 30 : (available - 40) / 2;
            int third = Math.Max(0, available - first - second);
            Assert.Equal(new[] { 10, first, second, third }, table.GetColumnWidths());
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IntegerOracleChecksFractionalRangesAndMixedWeightsOnEitherAxis(bool columns)
    {
        var random = new Random(475);
        for (int trial = 0; trial < 100; trial++)
        {
            using var table = new Root { ColumnCount = columns ? 4 : 1, RowCount = columns ? 1 : 4 };
            int[] weights = new int[4], low = new int[4], high = new int[4];
            for (int i = 0; i < 4; i++)
            {
                weights[i] = random.Next(0, 11);
                // Half-integers around even endpoints exercise both midpoint directions.
                low[i] = 2 * random.Next(0, 41);
                high[i] = low[i] + 2 * random.Next(1, 66);
                float min = low[i] + .5f, max = high[i] - .5f;
                if (columns) table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, weights[i], min, max));
                else table.RowStyles.Add(new RowStyle(SizeType.Percent, weights[i], min, max));
                if (weights[i] == 0) high[i] = low[i];
            }
            for (int sample = 0; sample < 20; sample++)
            {
                int space = random.Next(1, high.Sum() + 30);
                if (columns) table.Width = space;
                else table.Height = space;
                table.PerformLayout();
                int[] actual = columns ? table.GetColumnWidths() : table.GetRowHeights();
                int target = Math.Clamp(space, low.Sum(), high.Sum());
                var (shares, denominator) = ExactShares(target, weights, low, high);
                Assert.Equal(target, actual.Sum());
                for (int i = 0; i < actual.Length; i++)
                {
                    Assert.InRange(actual[i], shares[i] / denominator, high[i]);
                    if (shares[i] == low[i] * denominator && weights[i] == 0)
                        Assert.Equal(low[i], actual[i]);
                }
            }
        }
    }

    // A solution has rational scale with denominator at most the sum of
    // weights. Search exact integer costs, independent of the active-set solver.
    private static (int[] Shares, int Denominator) ExactShares(int target, int[] weights, int[] low, int[] high)
    {
        for (int d = 1; d <= Math.Max(1, weights.Sum()); d++)
        {
            int left = 0, right = d * high.Max();
            int Share(int i, int numerator) => Math.Clamp(numerator * weights[i], d * low[i], d * high[i]);
            while (left < right)
            {
                int mid = (left + right) / 2;
                int cost = 0;
                for (int i = 0; i < weights.Length; i++) cost += Share(i, mid);
                if (cost < target * d) left = mid + 1;
                else right = mid;
            }
            int[] shares = Enumerable.Range(0, weights.Length).Select(i => Share(i, left)).ToArray();
            if (shares.Sum() == target * d) return (shares, d);
        }
        throw new InvalidOperationException("No exact rational allocation.");
    }

    [Fact]
    public void ReplacementThenRemovingFinalBoundDuringPlacementRestoresLegacyGeometry()
    {
        using var table = new Root { ColumnCount = 1, RowCount = 1, Width = 300 };
        var first = new ColumnStyle(SizeType.Absolute, 200, 0, 100);
        table.ColumnStyles.Add(first);
        var child = new Control { Dock = DockStyle.Fill, Margin = Padding.Empty };
        table.Controls.Add(child, 0, 0);
        var widths = new List<int>();
        child.SizeChanged += (_, _) =>
        {
            widths.Add(child.Width);
            if (widths.Count == 1) table.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, 180, 0, 70);
            if (widths.Count == 2) table.ColumnStyles[0].MaxWidth = null;
        };
        first.MaxWidth = 120;
        Assert.Equal(new[] { 120, 70, 300 }, widths);
        Assert.Equal(new[] { 300 }, table.GetColumnWidths());
        Assert.Equal(180, table.ColumnStyles[0].Width);
    }

    [Fact]
    public void NonconvergentPlacementIsBoundedAndNextStableLayoutRecovers()
    {
        using var table = new Root { ColumnCount = 1, RowCount = 1, Width = 300 };
        var first = new ColumnStyle(SizeType.Absolute, 200, 0, 100);
        table.ColumnStyles.Add(first);
        var child = new Control { Dock = DockStyle.Fill, Margin = Padding.Empty };
        table.Controls.Add(child, 0, 0);
        int count = 0;
        bool oscillate = true;
        child.SizeChanged += (_, _) =>
        {
            if (!oscillate) return;
            Assert.True(++count <= 8);
            first.MaxWidth = child.Width == 120 ? 70 : 120;
        };
        first.MaxWidth = 120;
        Assert.Equal(8, count);
        oscillate = false;
        table.PerformLayout();
        Assert.Equal(first.MaxWidth, (float?)child.Width);
    }

    private sealed class MutationProbe : Control
    {
        internal Action? Measure;
        public override Size GetPreferredSize(Size proposedSize)
        {
            Measure?.Invoke();
            return new Size(180, 24);
        }
    }

    [Fact]
    public void ReplacementAndRemovalDuringMeasurementUseTheFinalRange()
    {
        using var table = new Root { ColumnCount = 1, RowCount = 1, Width = 300 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize, 0, 0, 120));
        var child = new MutationProbe { AutoSize = true, Margin = Padding.Empty };
        table.Controls.Add(child, 0, 0);
        int queries = 0;
        child.Measure = () =>
        {
            if (++queries == 1) table.ColumnStyles[0] = new ColumnStyle(SizeType.AutoSize, 0, 50, 70);
            if (queries == 2) table.ColumnStyles[0].MaxWidth = null;
        };
        Assert.Equal(180, table.PreferredSize.Width);
        Assert.InRange(queries, 2, 20);
        Assert.Null(table.ColumnStyles[0].MaxWidth);
        Assert.Equal(50, table.ColumnStyles[0].MinWidth);
    }
}
