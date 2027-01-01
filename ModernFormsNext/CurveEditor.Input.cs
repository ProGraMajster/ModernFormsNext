using System.Drawing;
using ModernFormsNext.Accessibility;
using static ModernFormsNext.CurveModel;

namespace ModernFormsNext;

public sealed partial class CurveEditor
{
    private sealed record Drag(int Pointer, long Id, CurveModel Start, Point Origin, Plot View, AccessibilityControlLifetime Lifetime)
    {
        // Keep a single override during a drag. A full 4096-point copy would
        // allocate on the large object heap for every pointer movement.
        public int Index { get; } = Start.Index(Id);
        public CurvePoint? Preview { get; set; }
        public CurveModel Result => Preview is { } p ? Start.Move(Id, p.X, p.Y) : Start;
    }

    private Drag? drag;

    internal readonly record struct Plot(Rectangle Box, double Scale, double Left, double Bottom, bool Mirror)
    {
        public float X(double fraction) => (float)(Mirror ? Box.Right - (fraction - Left) * Scale * Box.Width
            : Box.Left + (fraction - Left) * Scale * Box.Width);
        public float Y(double fraction) => (float)(Box.Bottom - (fraction - Bottom) * Scale * Box.Height);
        public PointF Map(CurveModel c, CurvePoint p) =>
            new(X(Fraction(p.X, c.MinX, c.MaxX)), Y(Fraction(p.Y, c.MinY, c.MaxY)));
        public bool Contains(PointF p) => p.X >= Box.Left && p.X <= Box.Right && p.Y >= Box.Top && p.Y <= Box.Bottom;
    }

    internal Plot View
    {
        get
        {
            var box = ClientRectangle;
            int pad = LogicalToDeviceUnits(14);
            box.Inflate(-pad, -pad);
            if (ShowLabels)
            {
                int size = LogicalToDeviceUnits(CurrentStyle.GetFontSize());
                box.Inflate(-Math.Min(box.Width / 4, size * 3), -size);
            }
            return new(box, Zoom, PanX * (1 - 1 / Zoom), PanY * (1 - 1 / Zoom), RightToLeft == RightToLeft.Yes);
        }
    }

    private long? Hit(Point location, Plot view)
    {
        double best = Math.Pow(LogicalToDeviceUnits(22), 2);
        long? hit = null;
        for (int i = 0; i < Points.Count; i++)
        {
            var p = view.Map(curve, Points[i]);
            double dx = p.X - location.X, dy = p.Y - location.Y;
            double distance = dx * dx + dy * dy;
            if (view.Contains(p) && distance <= best)
            {
                hit = Points[i].Id;
                best = distance;
            }
        }
        return hit;
    }

    private static double Snap(double value, double min, double max, double step)
    {
        if (value <= min) return min;
        if (value >= max) return max;
        if (step == 0) return value;
        double count = (value - min) / step;
        if (double.IsInfinity(value - min)) count = (value / 2 - min / 2) / step * 2;
        if (!double.IsFinite(count) || count >= 1L << 53) return value;
        return Math.Clamp(Math.FusedMultiplyAdd(Math.Round(count, MidpointRounding.AwayFromZero), step, min), min, max);
    }

    private long AllocateId()
    {
        while (curve.Index(nextId) >= 0) nextId++;
        return nextId++;
    }

    // Invalidated is synchronous. Release only the retiring gesture and do not resume
    // the caller if an observer started another gesture, changed state or moved the tree.
    private bool CancelEdit()
    {
        if (IsDisposed || Disposing) return false;
        if (drag is not { } previous) return true;
        long stamp = ++version;
        drag = null;
        Capture = false;
        Invalidate();
        return stamp == version && previous.Lifetime.IsCurrent;
    }

    private void Abort(Drag? pending, Exception failure)
    {
        if (pending == null || !ReferenceEquals(pending, drag)) return;
        try { CancelEdit(); }
        catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        CancelEdit();
        base.OnSizeChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        CancelEdit();
        base.OnRightToLeftChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e)
    {
        CancelEdit();
        base.OnDpiChanged(e);
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (drag != null && pointerId != null && pointerId != drag.Pointer) return;
        if (drag != null) version++;
        drag = null;
        base.CancelPointerInteraction(pointerId);
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        ObservePalette(Parent != null && Visible);
        CancelEdit();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) { version++; CancelEdit(); }
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        ObservePalette(Parent != null && Visible);
        if (!Visible) { version++; CancelEdit(); }
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        Drag? started = null;
        var lifetime = new AccessibilityControlLifetime(this);
        long stamp = version;
        try
        {
            base.OnMouseDown(e);
            var view = View;
            var box = view.Box;
            if (!Active || !lifetime.IsCurrent || stamp != version || e.Handled || drag != null ||
                box.Width <= 0 || box.Height <= 0) return;
            long? hit = Hit(e.Location, view);
            if (e.Button == MouseButtons.Right && hit is long remove)
            {
                Delete(remove);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            CurveModel start = curve;
            if (hit == null)
            {
                if (!view.Contains(e.Location) || Points.Count >= 4096) return;
                double fx = view.Left + (view.Mirror ? box.Right - e.X : e.X - box.Left) / (Zoom * box.Width);
                double fy = view.Bottom + (box.Bottom - e.Y) / (Zoom * box.Height);
                double x = Snap(Blend(curve.MinX, curve.MaxX, fx), curve.MinX, curve.MaxX, SnapX);
                double y = Snap(Blend(curve.MinY, curve.MaxY, fy), curve.MinY, curve.MaxY, SnapY);
                if (Points.Any(p => p.X == x)) return;
                hit = AllocateId();
                start = curve.Add(new(hit.Value, x, y));
            }
            version++;
            drag = started = new(e.PointerId, hit.Value, start, e.Location, view, lifetime);
            Capture = true;
            Invalidate();
        }
        catch (Exception failure)
        {
            if (drag == null && lifetime.IsCurrent) Capture = false;
            Abort(started, failure);
            throw;
        }
    }

    private void Preview(MouseEventArgs e)
    {
        if (drag is not { } d || d.Pointer != e.PointerId) return;
        if (!d.Lifetime.IsCurrent || !Active || d.View != View) { CancelEdit(); return; }
        var point = d.Start.Points[d.Index];
        var box = d.View.Box;
        double dx = ((double)e.X - d.Origin.X) / (Zoom * box.Width) * (d.View.Mirror ? -1 : 1);
        double dy = ((double)d.Origin.Y - e.Y) / (Zoom * box.Height);
        double x = Blend(curve.MinX, curve.MaxX, Fraction(point.X, curve.MinX, curve.MaxX) + dx);
        double y = Blend(curve.MinY, curve.MaxY, Fraction(point.Y, curve.MinY, curve.MaxY) + dy);
        var next = d.Start.Constrain(d.Index, dx == 0 ? point.X : Snap(x, curve.MinX, curve.MaxX, SnapX),
            dy == 0 ? point.Y : Snap(y, curve.MinY, curve.MaxY, SnapY));
        if (next == (d.Preview ?? point)) return;
        d.Preview = next == point ? null : next;
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var pending = drag;
        try
        {
            base.OnMouseMove(e);
            if (pending == null || pending.Pointer != e.PointerId || !ReferenceEquals(pending, drag)) return;
            if (!Capture || e.Handled) CancelEdit();
            else Preview(e);
        }
        catch (Exception failure) { Abort(pending, failure); throw; }
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        // The router releases capture even for a different button or pointer.
        var pending = drag;
        if (pending != null && (pending.Pointer != e.PointerId || e.Button != MouseButtons.Left))
        {
            Capture = true;
            base.OnMouseUp(e);
            return;
        }
        try
        {
            base.OnMouseUp(e);
            if (pending == null || !ReferenceEquals(pending, drag)) return;
            if (e.Handled) { CancelEdit(); return; }
            Preview(e);
            if (ReferenceEquals(drag, pending)) Commit(pending.Result, pending.Id);
        }
        catch (Exception failure) { Abort(pending, failure); throw; }
    }

    private void Delete(long id)
    {
        var next = curve.Remove(id);
        if (next != curve)
            Commit(next, id == selected ? next.Points[Math.Min(curve.Index(id), next.Points.Count - 1)].Id : selected);
    }

    private static double Step(double value, int direction, double min, double max, double step)
    {
        if (direction == 0) return value;
        double target = step > 0 ? Snap(value + direction * step, min, max, step)
            : Blend(min, max, Fraction(value, min, max) + direction * .01);
        if (direction > 0 && target <= value && value < max) return Math.BitIncrement(value);
        if (direction < 0 && target >= value && value > min) return Math.BitDecrement(value);
        return target;
    }

    private bool Nudge(CurvePoint point, int dx, int dy) => Commit(curve.Move(point.Id,
        Step(point.X, dx, curve.MinX, curve.MaxX, SnapX), Step(point.Y, dy, curve.MinY, curve.MaxY, SnapY)), point.Id);

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        var pending = drag;
        try
        {
            var lifetime = new AccessibilityControlLifetime(this);
            long stamp = version;
            base.OnKeyDown(e);
            if (e.Handled || !Active || stamp != version || !lifetime.IsCurrent) return;
            if (drag != null)
            {
                if (e.KeyCode == Keys.Escape) { CancelPointerInteraction(); e.Handled = true; }
                return;
            }
            int i = selected is long id ? curve.Index(id) : 0;
            var p = Points[i];
            int right = View.Mirror ? -1 : 1;
            switch (e.KeyCode)
            {
                case Keys.Home: SelectedPoint = Points[0]; break;
                case Keys.End: SelectedPoint = Points[^1]; break;
                case Keys.PageUp: SelectedPoint = Points[Math.Max(0, i - 1)]; break;
                case Keys.PageDown: SelectedPoint = Points[Math.Min(Points.Count - 1, i + 1)]; break;
                case Keys.Left: Nudge(p, -right, 0); break;
                case Keys.Right: Nudge(p, right, 0); break;
                case Keys.Up: Nudge(p, 0, 1); break;
                case Keys.Down: Nudge(p, 0, -1); break;
                case Keys.Delete: if (selected != null) Delete(p.Id); break;
                case Keys.Insert:
                    int j = Math.Min(i, Points.Count - 2);
                    double x = Snap(Blend(Points[j].X, Points[j + 1].X, .5), curve.MinX, curve.MaxX, SnapX);
                    if (Points.Count < 4096 && x > Points[j].X && x < Points[j + 1].X)
                    {
                        long added = AllocateId();
                        Commit(curve.Add(new(added, x, Snap(Evaluate(x), curve.MinY, curve.MaxY, SnapY))), added);
                    }
                    break;
                default: return;
            }
            e.Handled = true;
        }
        catch (Exception failure) { Abort(pending, failure); throw; }
    }
}
