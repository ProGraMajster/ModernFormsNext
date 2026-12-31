using System;
using System.Collections;

namespace ModernFormsNext.Layout;

internal partial class TableLayout
{
    internal readonly record struct BoundAxes (bool Columns, bool Rows)
    {
        internal bool Any => Columns || Rows;
    }

    // Reconcile finite callback chains in this pass. A caller which changes
    // bounds on every probe must not keep the UI thread in a layout loop.
    private const int MaxTrackPasses = 8;

    // Keep Panel's live-bounds result on the untouched axis unless an
    // AutoSize track depends on a child measured across a constrained span.
    private static bool NeedsCrossMeasurement (ContainerInfo info, bool columns)
    {
        TableLayoutStyleCollection target = columns ? info.ColumnStyles : info.RowStyles;
        TableLayoutStyleCollection other = columns ? info.RowStyles : info.ColumnStyles;
        var strips = columns ? info.Rows : info.Columns;
        foreach (var child in info.ChildrenInfo) {
            if (!CommonProperties.GetAutoSize (child.Element)) continue;
            int start = columns ? child.ColumnStart : child.RowStart;
            int end = start + (columns ? child.ColumnSpan : child.RowSpan);
            bool auto = false;
            for (int i = start; i < end; i++)
                if (i >= target.Count || target[i].SizeType == SizeType.AutoSize) { auto = true; break; }
            if (!auto) continue;
            if (child.Element is TableLayoutPanel nested && GetContainerInfo (nested).Bounds.Any) return true;
            start = columns ? child.RowStart : child.ColumnStart;
            end = Math.Min (Math.Min (strips.Length, other.Count), start + (columns ? child.RowSpan : child.ColumnSpan));
            for (int i = start; i < end; i++) {
                var style = other[i];
                int size = strips[i].MinSize - info.CellBorderWidth;
                if (style.SizeType == SizeType.Absolute) {
                    if (size != Pixels (style.Size)) return true;
                } else if ((style.Minimum > 0 && size == Pixels (style.Minimum))
                    || (style.Maximum.HasValue && size == Limit (style))) return true;
            }
        }
        return false;
    }

    internal static bool HasBounds (TableLayoutStyleCollection styles)
    {
        for (int i = 0; i < styles.Count; i++)
            if (styles[i].HasBounds) return true;
        return false;
    }

    // Keep room for the origin, margins and borders when converting logical coordinates.
    private const int CoordinateLimit = int.MaxValue / 2;
    private static int Pixels (double value) => value > 0 ? (int)Math.Min (Math.Round (value), CoordinateLimit) : 0;

    private static TableLayoutStyle? StyleAt (IList styles, int i)
        => i < styles.Count ? (TableLayoutStyle?)styles[i] : null;

    private static int Limit (TableLayoutStyle? style)
        => style?.Maximum is float max ? Pixels (max) : CoordinateLimit;

    private static double Weight (TableLayoutStyle? style)
        => style is { SizeType: SizeType.Percent, Size: > 0 } && float.IsFinite (style.Size) ? style.Size : 0;

    private static bool CanMeasure (TableLayoutStyle? style)
        => style?.SizeType != SizeType.Absolute && (style?.SizeType != SizeType.Percent || Weight (style) > 0);

    // Short spans are measured first. A capped cell passes unmet demand to the
    // other flexible cells within this span only. Interior borders count once.
    private static void ReserveSpan (IList styles, Strip[] strips, int start, int stop, long demand, int border)
    {
        demand -= (long)border * (stop - start - 1);
        for (int i = start; i < stop; i++)
            demand -= strips[i].MinSize;

        while (demand > 0) {
            int open = 0;
            for (int i = start; i < stop; i++) {
                var style = StyleAt (styles, i);
                if (CanMeasure (style) && strips[i].MinSize < Limit (style)) open++;
            }
            if (open == 0) break;
            for (int i = start; i < stop; i++) {
                var style = StyleAt (styles, i);
                int room = Limit (style) - strips[i].MinSize;
                if (!CanMeasure (style) || room <= 0) continue;
                int delta = (int)Math.Min (room, demand / open--);
                strips[i].MinSize += delta;
                demand -= delta;
            }
        }
    }

    private static int AllocateBounded (IList styles, Strip[] strips, int available, int border, bool measure)
    {
        long budget = Math.Max (0, available - (long)border * strips.Length);
        long fixedSize = 0, minimum = 0;
        double preferredScale = 0;
        for (int i = 0; i < strips.Length; i++) {
            var style = StyleAt (styles, i);
            double weight = Weight (style);
            int floor = Pixels (style?.Minimum ?? 0);
            // A child may have narrowed the interval since initialization.
            strips[i].MinSize = Math.Clamp (strips[i].MinSize, floor, Limit (style));
            if (weight > 0) {
                // A minimum is a floor, not a demand to inflate every other track.
                if (strips[i].MinSize > floor)
                    preferredScale = Math.Max (preferredScale, strips[i].MinSize / weight);
                strips[i].MinSize = floor;
                minimum += floor;
            } else {
                if (style?.SizeType == SizeType.Percent) strips[i].MinSize = floor;
                fixedSize += strips[i].MinSize;
            }
        }

        if (measure) {
            long preferred = fixedSize;
            for (int i = 0; i < strips.Length; i++) {
                var style = StyleAt (styles, i);
                if (Weight (style) > 0)
                    preferred += Math.Clamp (Pixels (Math.Ceiling (preferredScale * Weight (style))),
                        strips[i].MinSize, Limit (style));
            }
            budget = Math.Min (budget, preferred);
        }

        // Shrink AutoSize demand before overflowing hard minima and fixed declarations.
        long shortage = fixedSize + minimum - budget;
        for (int i = strips.Length - 1; i >= 0 && shortage > 0; i--) {
            var style = StyleAt (styles, i);
            if (style is not null && style.SizeType != SizeType.AutoSize) continue;
            int delta = (int)Math.Min (shortage, strips[i].MinSize - Pixels (style?.Minimum ?? 0));
            strips[i].MinSize -= delta;
            fixedSize -= delta;
            shortage -= delta;
        }

        long remaining = budget - fixedSize;
        // Solve sum(clamp(weight * scale, min, max)) = remaining. When both
        // limits bind, only freeze the side that stays bound as scale moves.
        // Keep the active set on the existing strips to avoid a per-pass allocation.
        for (int i = 0; i < strips.Length; i++)
            strips[i].ActivePercent = Weight (StyleAt (styles, i)) > 0;

        while (remaining > minimum) {
            double weights = 0;
            for (int i = 0; i < strips.Length; i++)
                if (strips[i].ActivePercent) weights += Weight (StyleAt (styles, i));
            if (weights == 0) break;
            double scale = remaining / weights;
            double total = 0;
            for (int i = 0; i < strips.Length; i++) {
                if (!strips[i].ActivePercent) continue;
                var style = StyleAt (styles, i);
                total += Math.Clamp (scale * Weight (style), strips[i].MinSize, Limit (style));
            }
            bool freezeMinima = total > remaining;
            bool changed = false;
            for (int i = 0; i < strips.Length; i++) {
                if (!strips[i].ActivePercent) continue;
                var style = StyleAt (styles, i);
                double share = scale * Weight (style);
                int floor = strips[i].MinSize;
                int cap = Limit (style);
                if (freezeMinima ? share >= floor : share <= cap) continue;
                strips[i].MinSize = freezeMinima ? floor : cap;
                strips[i].ActivePercent = false;
                minimum -= floor;
                remaining -= strips[i].MinSize;
                changed = true;
            }
            if (changed) continue;

            for (int i = 0; i < strips.Length; i++) {
                if (!strips[i].ActivePercent) continue;
                var style = StyleAt (styles, i);
                strips[i].MinSize = Math.Clamp (Pixels (Math.Floor (scale * Weight (style))), strips[i].MinSize, Limit (style));
            }
            break;
        }

        long extra = budget;
        for (int i = 0; i < strips.Length; i++) extra -= strips[i].MinSize;
        // Give fractional remainders to the last eligible percentages first.
        // Then extend AutoSize cells from the logical end. Absolute stays fixed.
        for (int pass = 0; pass < 2 && extra > 0; pass++) {
            for (int i = strips.Length - 1; i >= 0 && extra > 0; i--) {
                var style = StyleAt (styles, i);
                if (pass == 0 ? !strips[i].ActivePercent : (style?.SizeType ?? SizeType.AutoSize) != SizeType.AutoSize) continue;
                int delta = (int)Math.Min (extra, Limit (style) - strips[i].MinSize);
                strips[i].MinSize += delta;
                extra -= delta;
            }
        }

        for (int i = 0; i < strips.Length; i++) strips[i].MinSize += border;
        return Pixels (budget - extra + (long)border * strips.Length);
    }
}
