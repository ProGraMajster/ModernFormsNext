using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class ColorPicker
{
    /// <summary>Gets or sets the inner spectrum marker color. Defaults to white against a black outline.</summary>
    public SKColor MarkerColor
    {
        get;
        set { field = value; box.MarkerColor = hue.MarkerColor = value; box.Invalidate(); hue.Invalidate(); ring.Invalidate(); }
    } = SKColors.White;

    /// <summary>Gets or sets the ring focus stroke. Null resolves the active theme foreground on every paint.</summary>
    public SKColor? FocusColor { get; set { field = value; ring.Invalidate(); } }

    /// <summary>Gets or sets the alternating checkerboard tile. Null follows the theme border.</summary>
    public SKColor? CheckerColor { get; set { field = value; previous.Invalidate(); current.Invalidate(); fallback.Invalidate(); } }

    private sealed class Swatch : Control
    {
        private readonly ColorPicker owner;
        private readonly string caption;

        internal Swatch(ColorPicker owner, string caption)
        {
            this.owner = owner;
            this.caption = caption;
            TabStop = false;
            SetControlBehavior(ControlBehaviors.Selectable, false);
        }

        private SKColor? color;
        internal void Display(SKColor? value)
        {
            int version = owner.revision;
            color = value;
            AccessibleName = caption + " " + (value is SKColor c ? ColorHelper.ToHex(c) : "Unset");
            if (owner.Alive && owner.revision == version && !IsDisposed) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var area = ClientRectangle;
            using var paint = new SKPaint { Color = Theme.BackgroundColor };
            e.Canvas.DrawRect(0, 0, area.Width, area.Height, paint);
            if (color is SKColor fill)
            {
                int tile = Math.Max(1, LogicalToDeviceUnits(7));
                paint.Color = owner.CheckerColor ?? Theme.BorderHighColor;
                for (int y = 0; y < area.Height; y += tile)
                    for (int x = y / tile % 2 * tile; x < area.Width; x += tile * 2)
                        e.Canvas.DrawRect(x, y, tile, tile, paint);
                paint.Color = fill;
                e.Canvas.DrawRect(0, 0, area.Width, area.Height, paint);
            }
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = LogicalToDeviceUnits(2);
            paint.Color = Theme.ForegroundColor;
            if (color == null) e.Canvas.DrawLine(0, area.Height, area.Width, 0, paint);
            e.Canvas.DrawRect(0, 0, area.Width, area.Height, paint);
        }
    }

    private sealed class HueRing : Control
    {
        private readonly ColorPicker owner;
        private int gestureRevision;
        internal HueRing(ColorPicker picker)
        {
            owner = picker;
            AccessibleName = "Hue ring";
            SetControlBehavior(ControlBehaviors.Selectable);
            TabStop = true;
        }

        private (SKPoint Center, float Radius, float Stroke) Geometry()
        {
            var rect = ClientRectangle;
            float extent = Math.Min(rect.Width, rect.Height) / 2f;
            float stroke = Math.Min(extent * .55f, LogicalToDeviceUnits(40));
            return (new(rect.Width / 2f, rect.Height / 2f), extent - stroke / 2 - LogicalToDeviceUnits(4), stroke);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var (center, radius, stroke) = Geometry();
            if (radius <= 0) return;
            using var shader = SKShader.CreateSweepGradient(center,
                [SKColors.Red, SKColors.Yellow, SKColors.Lime, SKColors.Cyan, SKColors.Blue, SKColors.Magenta, SKColors.Red]);
            using var paint = new SKPaint { Style = SKPaintStyle.Stroke, IsAntialias = true, Shader = shader, StrokeWidth = stroke };
            e.Canvas.DrawCircle(center, radius, paint);
            paint.Shader = null;
            float angle = owner.Draft.Hue * MathF.PI / 180;
            var point = new SKPoint(center.X + MathF.Cos(angle) * radius, center.Y + MathF.Sin(angle) * radius);
            paint.StrokeWidth = LogicalToDeviceUnits(4);
            paint.Color = SKColors.Black;
            e.Canvas.DrawCircle(point, stroke / 3, paint);
            paint.StrokeWidth = LogicalToDeviceUnits(2);
            paint.Color = owner.MarkerColor;
            e.Canvas.DrawCircle(point, stroke / 3, paint);
            if (Focused)
            {
                paint.Color = owner.FocusColor ?? Theme.ForegroundColor;
                e.Canvas.DrawCircle(center, radius + stroke / 2 + LogicalToDeviceUnits(2), paint);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            gestureRevision = owner.revision;
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) Pick(e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture) Pick(e.Location);
        }

        private void Pick(Point location)
        {
            if (!owner.Alive || gestureRevision != owner.revision || !Visible) return;
            var (center, radius, stroke) = Geometry();
            float x = location.X - center.X, y = location.Y - center.Y;
            if (Math.Abs(MathF.Sqrt(x * x + y * y) - radius) <= stroke / 2)
                owner.EditHsv(MathF.Atan2(y, x) * 180 / MathF.PI, owner.Draft.Saturation, owner.Draft.Brightness);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.KeyCode is not (Keys.Left or Keys.Right or Keys.Up or Keys.Down)) return;
            e.Handled = true;
            owner.EditHsv(owner.Draft.Hue + (e.KeyCode is Keys.Left or Keys.Down ? -1 : 1),
                owner.Draft.Saturation, owner.Draft.Brightness);
        }
    }
}
