using ModernFormsNext.Accessibility;

namespace ModernFormsNext;

public sealed partial class TimelineScrubber
{
    // Products of a signed-domain distance and a pixel coordinate can exceed Int64.
    internal readonly record struct Axis(long First, long Last, int Margin, int Width, bool Reverse)
    {
        internal Int128 Length => (Int128)Last - First;
        internal int Pixel(long value)
        {
            int p = Length == 0 ? 0 : checked((int)((((Int128)Math.Clamp(value, First, Last) - First) * Width + Length / 2) / Length));
            return Margin + (Reverse ? Width - p : p);
        }

        internal long Time(int x)
        {
            long p = Math.Clamp((long)x - Margin, 0, Width);
            if (Reverse) p = Width - p;
            return checked((long)(First + (Length * p + Width / 2) / Width));
        }
    }

    internal Axis Geometry
    {
        get
        {
            int margin = Math.Min(Math.Max(0, (ScaledWidth - 1) / 2), LogicalToDeviceUnits(18));
            return new(left, right, margin, Math.Max(1, ScaledWidth - 2 * margin), RightToLeft == RightToLeft.Yes);
        }
    }

    private sealed class Gesture(TimelineScrubber owner, MouseEventArgs e, TimelinePart part, long value, int offset, int markerIndex)
    {
        internal readonly long Generation = ++owner.gestureGeneration;
        internal readonly AccessibilityControlLifetime Lifetime = new(owner);
        internal readonly int MarkerIndex = markerIndex;
        internal readonly int InitialY = e.Y;
        internal readonly int Id = e.PointerId;
        internal readonly PointerDeviceKind Kind = e.PointerKind;
        internal readonly TimelinePart Part = part;
        internal readonly int Offset = offset;
        internal long Time = value;
        internal int X = e.X;
        internal int? Second;
        internal int OtherX;
        // A shared surface may send only the last up or cancellation for a control.
        // Extra contacts never drive the zoom, but any of them might be that last release.
        internal HashSet<int>? AdditionalContacts;
        internal bool Includes(int id) => Id == id || Second == id || AdditionalContacts?.Contains(id) == true;
        internal bool Previewed;
        internal readonly int InitialX = e.X;
        internal readonly long Original = value;
        internal bool Owns(MouseEventArgs input) => input.PointerId == Id && input.PointerKind == Kind;
        internal TimelineEventArgs Args(bool canceled = false) => new(Part, At(Time), canceled);
    }

    private long gestureGeneration;
    private Gesture? drag;
    internal long Display(TimelinePart part) => drag?.Part == part ? drag.Time : ValueFor(part);
    private long ValueFor(TimelinePart part) => part switch { TimelinePart.Start => start, TimelinePart.End => end, _ => position };
    internal TimelinePart Active => active;

    // A terminal callback must never finish an interaction started by an observer
    // inside invalidation, a commit notification or a previous cleanup step.
    private bool Retiring(Gesture g) => drag == null && gestureGeneration == g.Generation && g.Lifetime.IsCurrent;

    private void Finish(Gesture g, bool canceled)
    {
        if (Retiring(g)) DragEnded?.Invoke(this, g.Args(canceled));
    }

    private void CancelDrag()
    {
        if (drag is not { } old) return;
        drag = null;
        try
        {
            Capture = false;
            if (IsDisposed || Disposing) return;
            ClearPointerVisualPressed(old.Id);
            if (old.Second.HasValue && Retiring(old)) ClearPointerVisualPressed(old.Second);
            if (old.AdditionalContacts != null)
                foreach (int id in old.AdditionalContacts)
                    if (Retiring(old)) ClearPointerVisualPressed(id);
            if (Retiring(old)) Invalidate();
        }
        catch
        {
            try { Finish(old, true); }
            catch (Exception) { /* Preserve the original invalidation failure. */ }
            throw;
        }
        Finish(old, true);
    }

    private void GeometryChanged()
    {
        revision++;
        CancelDrag();
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        GeometryChanged();
        base.OnSizeChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e)
    {
        GeometryChanged();
        base.OnDpiChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        GeometryChanged();
        base.OnRightToLeftChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        peerVersion++;
        GeometryChanged();
        base.OnParentChanged(e);
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (drag is { } old && pointerId is int id && !old.Includes(id)) return;
        long stamp = ++revision;
        CancelDrag();
        if (Current(stamp) && drag == null) base.CancelPointerInteraction(pointerId);
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        CancelPointerInteraction();
        base.OnLostFocus(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) CancelPointerInteraction();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) { peerVersion++; CancelPointerInteraction(); }
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && drag != null)
        {
            drag = null;
            Capture = false;
            revision++;
        }
        base.Dispose(disposing);
    }

    private int Nearest(long ticks)
    {
        int i = Bound(ticks);
        if (i > 0 && markers[i - 1].Time.Ticks >= left && (i == markers.Count || markers[i].Time.Ticks > right
            || (Int128)ticks - markers[i - 1].Time.Ticks <= (Int128)markers[i].Time.Ticks - ticks))
            i = Bound(markers[i - 1].Time.Ticks);
        return i < markers.Count && markers[i].Time.Ticks >= left && markers[i].Time.Ticks <= right ? i : -1;
    }

    private long Snap(long value)
    {
        if (interval == 0 || value == maximum || value == minimum) return value;
        Int128 low = value - ((Int128)value - minimum) % interval;
        Int128 high = Int128.Min(maximum, low + interval);
        return checked((long)(value - low < high - value ? low : high));
    }

    private long Limit(TimelinePart part, long value) => part switch
    {
        TimelinePart.Start => Math.Min(end, value),
        TimelinePart.End => Math.Max(start, value),
        _ => value
    };

    private void Preview(Gesture g, MouseEventArgs input)
    {
        int x = input.X;
        if (!g.Lifetime.IsCurrent) { CancelDrag(); return; }
        if (g.MarkerIndex >= 0)
        {
            int slop = LogicalToDeviceUnits(10);
            if (Math.Abs((long)x - g.InitialX) > slop || Math.Abs((long)input.Y - g.InitialY) > slop)
            {
                CancelDrag();
                return;
            }
            if (g.Previewed) return;
            g.Previewed = true;
            g.Time = markers[g.MarkerIndex].Time.Ticks;
            Invalidate();
            if (g == drag) PositionChanging?.Invoke(this, g.Args());
            return;
        }
        var axis = Geometry;
        long t = axis.Time((int)Math.Clamp((long)x - g.Offset, int.MinValue, int.MaxValue));
        int i = snap && t != left && t != right ? Nearest(t) : -1;
        long value = i >= 0 && Math.Abs(axis.Pixel(markers[i].Time.Ticks) - axis.Pixel(t)) <= LogicalToDeviceUnits(8)
            ? markers[i].Time.Ticks : Math.Clamp(Snap(t), left, right);
        // A click on a handle must not quantize an exact, possibly subpixel, offset.
        if (g.Part != TimelinePart.Position && x == g.InitialX) value = g.Original;
        value = Limit(g.Part, value);
        if (g.Previewed && value == g.Time) return;
        g.Previewed = true;
        g.Time = value;
        Invalidate();
        if (drag == g && g.Part == TimelinePart.Position) PositionChanging?.Invoke(this, g.Args());
    }

    // Cleanup belongs only to the initiating contact. An observer may already own a newer gesture.
    private void Abort(Gesture? g)
    {
        if (drag != g) return;
        try
        {
            if (g == null) Capture = false;
            else CancelDrag();
        }
        catch (Exception) { /* Preserve the initiating callback failure. */ }
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        var g = drag;
        long stamp = revision;
        try
        {
            base.OnMouseDown(e);
            if (!Current(stamp) || !Ready || drag != g || e.Button != MouseButtons.Left)
            {
                if (drag == null) Capture = false;
                return;
            }
            if (g != null)
            {
                if (e.PointerKind == PointerDeviceKind.Touch && g.Kind == e.PointerKind && !g.Includes(e.PointerId))
                {
                    if (g.Second == null)
                    {
                        g.Second = e.PointerId;
                        g.OtherX = e.X;
                        Invalidate();
                    }
                    else (g.AdditionalContacts ??= []).Add(e.PointerId);
                }
                return;
            }
            var axis = Geometry;
            int pendingMarker = -1;
            if (e.Y < ScaledHeight * 9L / 20)
            {
                int i = Nearest(axis.Time(e.X));
                if (i >= 0 && Math.Abs((long)axis.Pixel(markers[i].Time.Ticks) - e.X) <= LogicalToDeviceUnits(14))
                    pendingMarker = i;
            }
            active = TimelinePart.Position;
            int offset = 0;
            if (selection && e.Y >= ScaledHeight * 3L / 5)
            {
                int a = axis.Pixel(start), b = axis.Pixel(end);
                long da = start < left || start > right ? long.MaxValue : Math.Abs((long)a - e.X);
                long db = end < left || end > right ? long.MaxValue : Math.Abs((long)b - e.X);
                if (Math.Min(da, db) <= LogicalToDeviceUnits(22))
                {
                    active = da == db ? (e.Y < ScaledHeight * 4L / 5 ? TimelinePart.Start : TimelinePart.End)
                        : da < db ? TimelinePart.Start : TimelinePart.End;
                    offset = e.X - (active == TimelinePart.Start ? a : b);
                }
            }
            revision++;
            Capture = true;
            drag = g = new(this, e, active, ValueFor(active), offset, pendingMarker);
            DragStarted?.Invoke(this, g.Args());
            if (drag == g) Preview(g, e);
        }
        catch { Abort(g); throw; }
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var g = drag;
        try
        {
            base.OnMouseMove(e);
            if (g == null || g != drag || !Ready) return;
            if (!Capture) { CancelDrag(); return; }
            if (g.Second != null && e.PointerKind == g.Kind && (g.Owns(e) || e.PointerId == g.Second))
            {
                long previous = Math.Abs((long)g.X - g.OtherX);
                long anchor = Geometry.Time((int)(((long)g.X + g.OtherX) / 2));
                if (g.Owns(e)) g.X = e.X;
                else g.OtherX = e.X;
                long distance = Math.Abs((long)g.X - g.OtherX);
                if (previous > 0 && distance > 0)
                    Zoom(anchor, previous, distance, (int)(((long)g.X + g.OtherX) / 2));
            }
            else if (g.Owns(e)) { g.X = e.X; Preview(g, e); }
        }
        catch { Abort(g); throw; }
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        var g = drag;
        try
        {
            // The shared router releases capture before dispatching any pointer up.
            if (g != null && (!g.Owns(e) || e.Button != MouseButtons.Left)) Capture = true;
            base.OnMouseUp(e);
            if (g == null || drag != g || !Ready || e.Button != MouseButtons.Left) return;
            if (g.Second != null && g.Kind == e.PointerKind && g.Includes(e.PointerId))
            {
                CancelDrag();
                return;
            }
            if (!g.Owns(e)) return;
            Preview(g, e);
            if (g != drag) return;
            drag = null;
            Capture = false;
            try { Commit(g.Part, g.Time, g.MarkerIndex); }
            catch
            {
                try { Finish(g, false); }
                catch (Exception) { /* Keep the commit failure. */ }
                throw;
            }
            Finish(g, false);
        }
        catch { Abort(g); throw; }
    }

    private void Edit(TimelinePart part, long value, int index = -1)
    {
        if (!Ready || drag != null) return;
        long stamp = ++revision;
        var lifetime = new AccessibilityControlLifetime(this);
        active = part;
        value = Limit(part, Clamp(value, minimum, maximum));
        if (part == TimelinePart.Position) PositionChanging?.Invoke(this, new(part, At(value)));
        if (Ready && Current(stamp) && lifetime.IsCurrent) Commit(part, value, index);
    }

    private void Commit(TimelinePart part, long value, int index)
    {
        long stamp = ++revision;
        var lifetime = new AccessibilityControlLifetime(this);
        bool changed = ValueFor(part) != value;
        if (part == TimelinePart.Start) start = value;
        else if (part == TimelinePart.End) end = value;
        else { position = value; marker = index; }
        if (value < left || value > right) View((Int128)value - Geometry.Length / 2, Geometry.Length);
        Invalidate();
        if (!Ready || !Current(stamp) || !lifetime.IsCurrent) return;
        if (changed)
        {
            if (part == TimelinePart.Position) PositionChanged?.Invoke(this, EventArgs.Empty);
            else SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
        if (Ready && Current(stamp) && lifetime.IsCurrent && part == TimelinePart.Position)
            SeekRequested?.Invoke(this, new(part, At(value)));
        if (Ready && Current(stamp) && lifetime.IsCurrent) NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
    }

    private void View(Int128 first, Int128 length)
    {
        left = Clamp(first, minimum, checked((long)(maximum - length)));
        right = checked((long)(left + length));
    }

    private void Zoom(long anchor, long numerator, long denominator, int? pixel = null)
    {
        var axis = Geometry;
        if (axis.Length == 0) return;
        var length = Int128.Clamp(axis.Length * numerator / denominator, 1, (Int128)maximum - minimum);
        long pivot = pixel ?? axis.Pixel(anchor);
        long p = Math.Clamp(pivot - axis.Margin, 0, axis.Width);
        View(anchor - length * (axis.Reverse ? axis.Width - p : p) / axis.Width, length);
        revision++;
        Invalidate();
    }

    private void Pan(int direction)
    {
        var length = Geometry.Length;
        View(left + direction * Int128.Max(1, length / 5), length);
        revision++;
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        long stamp = revision;
        base.OnMouseWheel(e);
        if (e.Handled || !Current(stamp) || !Ready || drag != null || (e.Delta.X == 0 && e.Delta.Y == 0)) return;
        e.Handled = true;
        if (e.Shift || e.Delta.X != 0) Pan((Geometry.Reverse ? -1 : 1) * (e.Delta.X != 0 ? Math.Sign(e.Delta.X) : -Math.Sign(e.Delta.Y)));
        else if (e.Delta.Y != 0) Zoom(Geometry.Time(e.X), e.Delta.Y > 0 ? 1 : 2, e.Delta.Y > 0 ? 2 : 1, e.X);
    }

    private long Step => interval > 0 ? interval : checked((long)Int128.Max(1, Geometry.Length / 100));
    private void StepPart(TimelinePart part, int direction, bool page = false)
    {
        long current = ValueFor(part);
        Int128 step = page ? Int128.Max(Step, Geometry.Length / 10) : Step;
        long next = Clamp(current + direction * step, minimum, maximum);
        if (interval > 0 && !page)
        {
            Int128 remainder = ((Int128)current - minimum) % interval;
            if (remainder != 0) next = Clamp(current - remainder + (direction > 0 ? interval : 0), minimum, maximum);
        }
        Edit(part, Snap(next));
    }

    private int NavigationTarget(int direction)
    {
        int i = marker >= 0 ? marker + direction : direction > 0 ? Bound(position) : Bound(position, true) - 1;
        return i < 0 || i >= markers.Count || markers[i].Time < Minimum || markers[i].Time > Maximum ? -1 : i;
    }

    private bool Navigate(int direction)
    {
        int i = NavigationTarget(direction);
        if (i < 0) return false;
        Edit(TimelinePart.Position, markers[i].Time.Ticks, i);
        return true;
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        long stamp = revision;
        base.OnKeyDown(e);
        if (!Ready || !Current(stamp) || e.Handled || e.AltGraph || e.Alt) return;
        if (drag != null)
        {
            if (e.KeyCode == Keys.Escape) { e.Handled = true; CancelPointerInteraction(); }
            return;
        }
        int dir = (e.KeyCode == Keys.Left ? -1 : 1) * (Geometry.Reverse ? -1 : 1);
        switch (e.KeyCode)
        {
            case Keys.Left:
            case Keys.Right:
                if (e.Control) Navigate(dir);
                else if (e.Shift) Pan(dir);
                else StepPart(active, dir);
                break;
            case Keys.Home: Edit(active, minimum); break;
            case Keys.End: Edit(active, maximum); break;
            case Keys.PageUp: StepPart(active, 1, true); break;
            case Keys.PageDown: StepPart(active, -1, true); break;
            case Keys.Up:
            case Keys.Add:
            case Keys.Oemplus: Zoom(Math.Clamp(position, left, right), 1, 2); break;
            case Keys.Down:
            case Keys.Subtract:
            case Keys.OemMinus: Zoom(Math.Clamp(position, left, right), 2, 1); break;
            case Keys.F6 when selection:
                active = (TimelinePart)(((int)active + 1) % 3);
                revision++;
                Invalidate();
                NotifyAccessibilityClients(AccessibleEvents.RangeValueChanged);
                break;
            default: return;
        }
        e.Handled = true;
    }
}
