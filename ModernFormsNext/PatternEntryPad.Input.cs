using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class PatternEntryPad
{
    // Routed coordinates are in device pixels. Geometry and keyboard input are logical.
    private PointF Logical(MouseEventArgs e) => new((float)(e.X / Scaling), (float)(e.Y / Scaling));

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        bool conflict = pointer.HasValue;
        Cancel();
        int node = Hit(Logical(e));
        if (!conflict && e.Button == MouseButtons.Left && Ready && Capture && node >= 0)
        {
            pointer = e.PointerId;
            kind = e.PointerKind;
            previous = Logical(e);
            Begin(node);
            Invalidate();
        }
        else Capture = false;
        base.OnMouseDown(e);
    }

    private bool Move(MouseEventArgs e)
    {
        if (pointer == null) return false;
        var location = Logical(e);
        if (!Ready || pointer != e.PointerId || kind != e.PointerKind ||
            !new RectangleF(0, 0, Width, Height).Contains(location))
        {
            Cancel();
            return false;
        }
        Traverse(previous, location);
        if (pointer == null) return false;
        previous = location;
        return true;
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (pointer != null && !Capture) Cancel();
        if (Move(e)) Invalidate();
        base.OnMouseMove(e);
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        // RaiseMouseUp has already released this capture. Finish before notifying
        // MouseUp subscribers so nested input cannot be completed by this release.
        if (pointer != null)
        {
            if (e.Button == MouseButtons.Left && Move(e) && Hit(Logical(e)) >= 0) Complete();
            else Cancel();
        }
        base.OnMouseUp(e);
    }

    internal override bool OwnsTouchDrag(int pointerId) => pointer == pointerId && Capture;

    internal override void OnCaptureLost()
    {
        if (pointer.HasValue) Cancel();
    }

    internal override void CancelPointerInteraction(int? pointerId = null)
    {
        if (pointer.HasValue) Cancel();
        base.CancelPointerInteraction(pointerId);
    }

    internal override void CancelKeyboardInteraction()
    {
        Cancel();
        base.CancelKeyboardInteraction();
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Modifiers == Keys.None && HandleKey(e.KeyCode)) e.SuppressKeyPress = true;
        base.OnKeyDown(e);
    }

    private bool HandleKey(Keys key)
    {
        switch (key)
        {
            case Keys.Escape:
            case Keys.Back:
            case Keys.BrowserBack:
                Cancel();
                return true;
            case Keys.Enter:
                if (pointer == null) Complete();
                return true;
            case Keys.F2 when alternativeRequested != null:
                Cancel();
                alternativeRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case Keys.Space:
                Choose(cursor);
                return true;
            case Keys.Left or Keys.Right or Keys.Up or Keys.Down:
                if (pointer != null || cursor < 0) return true;
                int dx = key == Keys.Left ? -1 : key == Keys.Right ? 1 : 0;
                int dy = key == Keys.Up ? -1 : key == Keys.Down ? 1 : 0;
                int x = cursor % columns, y = cursor / columns;
                while ((uint)(x += dx) < columns && (uint)(y += dy) < rows)
                {
                    if (!Available(y * columns + x)) continue;
                    cursor = y * columns + x;
                    Invalidate();
                    break;
                }
                return true;
            default:
                return false;
        }
    }

    private void Choose(int node)
    {
        if (!Ready || pointer != null || !Available(node)) return;
        cursor = node;
        if (count == 0) Begin(node);
        else Traverse(Center(trail[count - 1]), Center(node));
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnLostFocus(EventArgs e)
    {
        Cancel();
        cursor = First();
        base.OnLostFocus(e);
    }

    /// <inheritdoc/>
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) Cancel();
        base.OnEnabledChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) Cancel();
        base.OnVisibleChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnParentChanged(EventArgs e)
    {
        Cancel();
        base.OnParentChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(EventArgs e)
    {
        Cancel();
        base.OnSizeChanged(e);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) Cancel();
        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Cell < 4 || IsDisposed) return;
        using var paint = new SKPaint { IsAntialias = true };
        using var save = new SKAutoCanvasRestore(e.Canvas);
        e.Canvas.Scale((float)e.Scaling);
        float radius = Math.Min(diameter / 2f, Cell / 4);
        var accent = path ?? Theme.AccentColor;
        if (!concealed)
        {
            paint.Color = accent;
            paint.StrokeWidth = Math.Min(stroke, radius);
            for (int i = 1; i < count; i++)
            {
                var a = Center(trail[i - 1]);
                var b = Center(trail[i]);
                e.Canvas.DrawLine(a.X, a.Y, b.X, b.Y, paint);
            }
        }
        using var font = ShowNodeNumbers ? new SKFont(Theme.UIFont, Math.Min(Theme.FontSize, radius * .95f)) : null;
        for (int i = 0; i < rows * columns; i++)
        {
            var p = Center(i);
            paint.Color = !Enabled || !Available(i) ? Theme.ForegroundDisabledColor
                : !concealed && (visited & (1UL << i)) != 0 ? accent : dot ?? Theme.ForegroundColor;
            e.Canvas.DrawCircle(p.X, p.Y, radius, paint);
            if (font != null && font.Size >= 8)
            {
                var color = paint.Color;
                paint.Color = 299 * color.Red + 587 * color.Green + 114 * color.Blue > 145000 ? SKColors.Black : SKColors.White;
                e.Canvas.DrawText(NodeLabels[i], p.X, p.Y - (font.Metrics.Ascent + font.Metrics.Descent) / 2,
                    SKTextAlign.Center, font, paint);
            }
        }
        if (Focused && cursor >= 0 && pointer == null)
        {
            var p = Center(cursor);
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = Math.Min(2, Cell / 10);
            paint.Color = Theme.AccentColor;
            e.Canvas.DrawCircle(p.X, p.Y, Cell / 3, paint);
        }
    }
}
