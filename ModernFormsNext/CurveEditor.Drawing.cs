using System.Globalization;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using static ModernFormsNext.CurveModel;

namespace ModernFormsNext;

public sealed partial class CurveEditor
{
    private IPlatformAccessibilitySettings? settings;
    private PlatformColorValues? contrast;

    // Preferences are supplied on the UI thread. Observe only during the visible
    // lifetime so a process-wide provider cannot retain a detached editor.
    private void ObservePalette(bool visible)
    {
        var next = visible && !DesignMode && !IsDisposed && !Disposing
            ? AvaloniaGlobals.GetService<IPlatformSettings>() as IPlatformAccessibilitySettings : null;
        if (ReferenceEquals(settings, next)) return;
        if (settings != null) settings.AccessibilityPreferencesChanged -= PreferencesChanged;
        settings = next;
        contrast = null;
        if (next == null) return;
        next.AccessibilityPreferencesChanged += PreferencesChanged;
        PreferencesChanged(next, next.GetAccessibilityPreferences());
    }

    private void PreferencesChanged(object? sender, PlatformAccessibilityPreferences preferences)
    {
        if (!ReferenceEquals(settings, sender) || IsDisposed || Disposing) return;
        contrast = preferences.ColorValues is { ContrastPreference: ColorContrastPreference.High } colors ? colors : null;
        Invalidate();
    }

    internal int PathBuilds => drawing.Builds;

    internal void DrawCurve(PaintEventArgs e) =>
        drawing.Draw(this, e.Canvas, drag?.Preview ?? curve, drag?.Id ?? selected, View);

    private sealed class CurveDrawing : IDisposable
    {
        private SKPaint? paint;
        private SKPath? path;
        private CurveModel? source;
        private Plot plot;
        private readonly SKTextBlob?[] labels = new SKTextBlob?[4];
        private SKTypeface? face;
        private int fontSize;
        private CultureInfo? culture;
        internal int Builds { get; private set; }

        private void Build(CurveModel model, Plot view)
        {
            if (model == source && view == plot) return;
            using var builder = new SKPathBuilder();
            var p = view.Map(model, model.Points[0]);
            builder.MoveTo(view.X(0), p.Y);
            builder.LineTo(p.X, p.Y);
            for (int i = 1; i < model.Points.Count; i++)
            {
                var q = view.Map(model, model.Points[i]);
                if (model.Interpolation == CurveInterpolation.Linear) builder.LineTo(q.X, q.Y);
                else
                {
                    // Linear X parameterization and horizontal end tangents reproduce
                    // the model's smoothstep exactly, without a per-pixel sampling loop.
                    float third = (q.X - p.X) / 3;
                    builder.CubicTo(p.X + third, p.Y, q.X - third, q.Y, q.X, q.Y);
                }
                p = q;
            }
            builder.LineTo(view.X(1), p.Y);
            var replacement = builder.Detach();
            path?.Dispose();
            path = replacement;
            source = model;
            plot = view;
            ClearLabels();
            Builds++;
        }

        internal void Draw(CurveEditor owner, SKCanvas canvas, CurveModel model, long? active, Plot view)
        {
            var b = view.Box;
            if (b.Width <= 0 || b.Height <= 0) return;
            Build(model, view);
            paint ??= new SKPaint { IsAntialias = true };
            float unit = Math.Max(1, owner.LogicalToDeviceUnits(2) / 2f);
            var ink = owner.Enabled ? owner.CurrentStyle.GetForegroundColor() : Theme.ForegroundDisabledColor;
            var accent = owner.Enabled ? Theme.AccentColor : ink;
            if (owner.contrast is { } palette)
            {
                if (palette.BackgroundColor is { } back)
                {
                    var area = owner.ClientRectangle;
                    paint.Style = SKPaintStyle.Fill;
                    paint.Color = new SKColor(back.R, back.G, back.B);
                    canvas.DrawRect(area.Left, area.Top, area.Width, area.Height, paint);
                }
                if (palette.ForegroundColor is { } fore) ink = new SKColor(fore.R, fore.G, fore.B);
                accent = ink;
            }
            var rect = new SKRect(b.Left, b.Top, b.Right, b.Bottom);
            canvas.Save();
            try
            {
                canvas.ClipRect(rect);
                paint.Style = SKPaintStyle.Fill;
                paint.Color = accent.WithAlpha(52);
                if (owner.Histogram is { Count: > 0 } bins)
                {
                    for (int i = 0; i < bins.Count; i++)
                    {
                        float x = view.X((double)i / bins.Count), end = view.X((i + 1d) / bins.Count);
                        canvas.DrawRect(new SKRect(Math.Min(x, end), view.Y(bins[i]), Math.Max(x, end), view.Y(0)), paint);
                    }
                }
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = unit;
                paint.Color = ink.WithAlpha(60);
                if (owner.ShowGrid)
                    for (int i = 1; i < 10; i++)
                    {
                        float x = b.Left + b.Width * (i / 10f), y = b.Top + b.Height * (i / 10f);
                        canvas.DrawLine(x, b.Top, x, b.Bottom, paint);
                        canvas.DrawLine(b.Left, y, b.Right, y, paint);
                    }
                paint.Color = ink;
                paint.StrokeWidth = 2 * unit;
                canvas.DrawPath(path!, paint);
            }
            finally { canvas.Restore(); }

            paint.StrokeWidth = unit;
            if (owner.ShowAxes) canvas.DrawRect(rect, paint);
            if (owner.Selected && owner.ShowFocusCues)
            {
                rect.Inflate(11 * unit, 11 * unit);
                canvas.DrawRect(rect, paint);
            }
            for (int i = 0; i < model.Points.Count; i++)
            {
                var point = model.Points[i];
                var position = view.Map(model, point);
                if (!view.Contains(position)) continue;
                paint.Color = accent;
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawCircle(position.X, position.Y, 5 * unit, paint);
                paint.Style = SKPaintStyle.Stroke;
                paint.Color = ink;
                canvas.DrawCircle(position.X, position.Y, 5 * unit, paint);
                if (point.Id == active) canvas.DrawCircle(position.X, position.Y, 9 * unit, paint);
            }
            if (!owner.ShowLabels) return;
            var typeface = owner.CurrentStyle.GetFont();
            int size = Math.Max(1, owner.LogicalToDeviceUnits(owner.CurrentStyle.GetFontSize()));
            if (face != typeface || fontSize != size || culture != CultureInfo.CurrentCulture)
            {
                ClearLabels();
                face = typeface;
                fontSize = size;
                culture = CultureInfo.CurrentCulture;
            }
            if (labels[0] == null)
            {
                // Numeric ticks need no rich-text layout. Cache the shaped glyphs alongside
                // the current viewport, using the borrowed theme face at device size.
                using var font = new SKFont(typeface, size);
                SKTextBlob? Label(double v) => SKTextBlob.Create(v.ToString("G4", culture), font);
                labels[0] = Label(Blend(model.MinX, model.MaxX, view.Left));
                labels[1] = Label(Blend(model.MinX, model.MaxX, view.Left + 1 / view.Scale));
                labels[2] = Label(Blend(model.MinY, model.MaxY, view.Bottom));
                labels[3] = Label(Blend(model.MinY, model.MaxY, view.Bottom + 1 / view.Scale));
            }
            if (labels[0] == null || labels[1] == null || labels[2] == null || labels[3] == null)
            {
                ClearLabels();
                return;
            }
            paint.Style = SKPaintStyle.Fill;
            float gap = owner.LogicalToDeviceUnits(10);
            var left = labels[view.Mirror ? 1 : 0]!;
            var right = labels[view.Mirror ? 0 : 1]!;
            if (left.Bounds.Width + right.Bounds.Width < b.Width)
            {
                canvas.DrawText(left, b.Left, b.Bottom + gap + size, paint);
                canvas.DrawText(right, b.Right - right.Bounds.Right, b.Bottom + gap + size, paint);
            }
            if (b.Height > 2 * size)
                for (int i = 2; i < 4; i++)
                {
                    var label = labels[i]!;
                    float x = b.Left - gap - label.Bounds.Right;
                    if (x >= 0) canvas.DrawText(label, x, i == 2 ? b.Bottom : b.Top + size, paint);
                }
        }

        private void ClearLabels()
        {
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i]?.Dispose();
                labels[i] = null;
            }
        }

        public void Dispose()
        {
            path?.Dispose();
            paint?.Dispose();
            ClearLabels();
            path = null;
            paint = null;
            source = null;
        }
    }
}
