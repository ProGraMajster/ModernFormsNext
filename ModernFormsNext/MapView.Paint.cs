using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class MapView
{
    private int CreditHeight
    {
        get
        {
            if (string.IsNullOrEmpty(Attribution) || Width <= 0) return 0;
            var size = TextMeasurer.MeasureText(Attribution, this, new Size(Math.Max(1, ScaledWidth), int.MaxValue));
            return 4 + (int)Math.Ceiling(size.Height / Scaling);
        }
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        float scale = (float)e.Scaling;
        int credit = CreditHeight;
        int bottom = Math.Max(0, ScaledHeight - LogicalToDeviceUnits(credit));
        var canvas = e.Canvas;
        canvas.Save();
        try
        {
            canvas.ClipRect(new SKRect(0, 0, ScaledWidth, bottom));
            if (provider != null && bottom > 0 && Mounted)
            {
                if (!planned) PlanTiles();
                foreach (var (key, bounds) in placements)
                    if (tiles.TryGetValue(key, out var image))
                        canvas.DrawBitmap(image, new SKRect(bounds.Left * scale, bounds.Top * scale,
                            bounds.Right * scale, bounds.Bottom * scale), SKSamplingOptions.Default);
            }
            canvas.Save();
            try { PaintOverlay?.Invoke(this, e); }
            finally { canvas.Restore(); }
            if (IsDisposed || Disposing) return;
            using var paint = new SKPaint { IsAntialias = true };
            foreach (var marker in Markers)
                if (marker.Id != selectedId) DrawPin(canvas, marker, false, scale, bottom, paint);
            if (selectedId != null) DrawPin(canvas, Markers[selectedId], true, scale, bottom, paint);
        }
        finally { canvas.Restore(); }
        if (credit > 0)
        {
            using var background = new SKPaint { Color = CurrentStyle.GetBackgroundColor().WithAlpha(255) };
            canvas.DrawRect(0, bottom, ScaledWidth, ScaledHeight - bottom, background);
            canvas.DrawText(Attribution, new Rectangle(0, bottom, ScaledWidth, ScaledHeight - bottom),
                this, ContentAlignment.MiddleCenter);
        }
        if (Focused && Enabled)
            canvas.DrawRectangle(new Rectangle(0, 0, ScaledWidth - 1, ScaledHeight - 1), Theme.AccentColor2);
        base.OnPaint(e);
    }

    private void DrawPin(SKCanvas canvas, MapMarker marker, bool selected, float scale, int bottom, SKPaint paint)
    {
        var point = ToClient(marker.Position);
        float x = point.X * scale, y = point.Y * scale;
        float radius = (selected ? 14 : 11) * scale;
        if (x < -radius || x >= ScaledWidth + radius || y < -radius || y >= bottom + radius) return;
        paint.Color = CurrentStyle.GetBackgroundColor().WithAlpha(255);
        canvas.DrawCircle(x, y, radius + 2 * scale, paint);
        paint.Color = !Enabled ? Theme.ForegroundDisabledColor : selected ? Theme.AccentColor2 : Theme.AccentColor;
        canvas.DrawCircle(x, y, radius, paint);
        if (marker.Icon != null)
            canvas.DrawBitmap(marker.Icon, new SKRect(x - radius, y - radius, x + radius, y + radius), SKSamplingOptions.Default);

        string label = selected ? marker.Callout ?? marker.Label : marker.Label;
        int width = Math.Min(ScaledWidth, LogicalToDeviceUnits(selected ? 200 : 120));
        int height = Math.Min(bottom, LogicalToDeviceUnits(CurrentStyle.GetFontSize() * 2));
        if (width <= 0 || height <= 0) return;
        int top = (int)(y - radius - 4 * scale) - height;
        if (top < 0) top = (int)(y + radius + 4 * scale);
        var rect = new Rectangle(Math.Clamp((int)x - width / 2, 0, ScaledWidth - width),
            Math.Clamp(top, 0, bottom - height), width, height);
        paint.Color = CurrentStyle.GetBackgroundColor().WithAlpha(255);
        canvas.DrawRoundRect(rect.X, rect.Y, width, height, 5 * scale, 5 * scale, paint);
        canvas.DrawText(label, rect, this, ContentAlignment.MiddleCenter, maxLines: 1, ellipsis: true);
    }
}
