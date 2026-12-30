using System;

namespace ModernFormsNext;

public sealed partial class VelocitySlider
{
    private bool Horizontal => Orientation == Orientation.Horizontal;
    private int Direction => Inverted ^ (Horizontal && RightToLeft == RightToLeft.Yes) ? -1 : 1;
    private int Length => Horizontal ? ScaledWidth : ScaledHeight;
    private int Thumb => Math.Max(1, Math.Min(Math.Min(ScaledWidth, ScaledHeight), LogicalToDeviceUnits(18)));
    private double Travel => Math.Max(0, Length - Thumb) / 2d;

    internal bool OwnsDrag(int x, int y) => Horizontal ? Math.Abs(x) >= Math.Abs(y) : Math.Abs(y) >= Math.Abs(x);

    private void MoveTo(MouseEventArgs e)
    {
        double offset = Horizontal ? e.X - Length / 2d : Length / 2d - e.Y;
        double position = Travel == 0 ? 0 : Math.Clamp(Direction * offset / Travel, -1, 1);
        Request(position, Map(position), e.PointerId, Keys.None);
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        var parent = Parent;
        try { base.OnMouseDown(e); }
        catch
        {
            Capture = false;
            throw;
        }
        if (e.Button != MouseButtons.Left || !Available || parent != Parent || !Capture || active != null)
        {
            if (active?.Pointer == null) Capture = false;
            return;
        }
        // A scrolling surface defers movement until the first dominant-axis drag.
        if (e.PointerKind == PointerDeviceKind.Touch && DeferTouch)
            Request(0, 0, e.PointerId, Keys.None);
        else MoveTo(e);
    }

    internal bool DeferTouch { get; set; }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var current = active;
        try { base.OnMouseMove(e); }
        catch (Exception error)
        {
            Abort(current, error);
            throw;
        }
        if (!DeferTouch && current?.Pointer == e.PointerId && active == current && Capture) MoveTo(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (active is { Pointer: int id } current)
        {
            if (e.Button == MouseButtons.Left && id == e.PointerId) Release(current);
            else Capture = true;
        }
        base.OnMouseUp(e);
    }

    internal override void OnCaptureCleared()
    {
        if (active?.Pointer != null) Reset();
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (active?.Pointer is int id && pointerId != null && id != pointerId) return;
        var current = active;
        try { base.CancelPointerInteraction(pointerId); }
        finally { if (current?.Pointer != null && active == current) Reset(); }
    }

    internal override void CancelKeyboardInteraction()
    {
        try { if (active is { Pointer: null }) Reset(); }
        finally { base.CancelKeyboardInteraction(); }
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Escape or Keys.BrowserBack && active != null)
        {
            e.Handled = true;
            Reset();
        }
        else if (Available && active?.Pointer == null && !e.Alt && !e.Control)
        {
            int sign = e.KeyCode switch
            {
                Keys.Right when Horizontal => 1,
                Keys.Left when Horizontal => -1,
                Keys.Up when !Horizontal => 1,
                Keys.Down when !Horizontal => -1,
                Keys.Home => -1,
                Keys.End => 1,
                _ => 0
            };
            if (sign != 0)
            {
                e.Handled = true;
                double next = sign * Direction * (e.KeyCode is Keys.Home or Keys.End ? 1 :
                    Math.Min(1, KeyboardStep + (active?.Key == e.KeyCode ? Math.Abs(Rate) : 0)));
                Request(next, next, null, e.KeyCode);
            }
        }
        var request = active;
        try { base.OnKeyDown(e); }
        catch (Exception error)
        {
            Abort(request, error);
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (active is { Pointer: null } current && current.Key == e.KeyCode)
        {
            e.Handled = true;
            Release(current);
        }
        base.OnKeyUp(e);
    }

    internal bool Nudge(int sign)
    {
        if (!Available || active != null) return false;
        Control root = this;
        while (root.Parent != null) root = root.Parent;
        if (!root.IsCommandRoutingRoot || !root.IsFocusRootAvailable) return false;
        double value = sign * KeyboardStep;
        Request(value, value, null, Keys.None);
        if (active is { Key: Keys.None, Pointer: null } current)
        {
            // Assistive actions have no matching release. Give them a bounded one-shot impulse.
            try { Emit(TimeSpan.FromMilliseconds(100)); }
            catch (Exception error)
            {
                Abort(current, error);
                throw;
            }
            if (active == current) Reset();
        }
        return true;
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        try { Reset(); }
        finally { base.OnLostFocus(e); }
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        try { Reset(); }
        finally { base.OnParentChanged(e); }
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        try { if (!Enabled) Reset(); }
        finally { base.OnEnabledChanged(e); }
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        try { if (!Visible) Reset(); }
        finally { base.OnVisibleChanged(e); }
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        try { Reset(); }
        finally { base.OnRightToLeftChanged(e); }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        try
        {
            if (disposing && !retired)
            {
                retired = true;
                Reset();
            }
        }
        finally { base.Dispose(disposing); }
    }
}
