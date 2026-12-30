using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Rendering.Skia;
using SkiaSharp;

namespace ModernFormsNext;

public partial class Control
{
    private WatermarkRenderer? watermarkRenderer;

    /// <summary>Gets or sets a visual annotation above this control's managed content and below focus adorners.</summary>
    /// <value>Null by default. Assign null to detach and release the local cache.</value>
    /// <remarks>Set on the UI thread. A different instance releases the old cache, observes the new
    /// brush and requests repaint without layout, input or accessibility changes. Code only.
    /// The layer draws on managed Skia content only. Same-window child HWNDs and Android native
    /// Views occupy a separate band above Skia, including hosted browser and video surfaces.
    /// A headless lease cannot verify native stacking. Visible annotations appear in rendered pixels.</remarks>
    /// <exception cref="ObjectDisposedException">The target is disposing or disposed.</exception>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WatermarkLayer? Watermark
    {
        get => watermarkRenderer?.Layer;
        set
        {
            ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
            if (ReferenceEquals(Watermark, value)) return;
            watermarkRenderer?.Dispose();
            watermarkRenderer = value is null ? null : new WatermarkRenderer(this, value);
            Invalidate();
        }
    }

    /// <summary>Discards cached artwork and requests repaint after borrowed painter state changes.</summary>
    /// <remarks>Call on the UI thread. Does nothing without an attached layer. No layout or change event is raised.</remarks>
    public void InvalidateWatermark() => watermarkRenderer?.Invalidate(this);

    private sealed class WatermarkRenderer : IDisposable
    {
        internal WatermarkLayer Layer { get; }
        private readonly Observer observer;
        private SKPaint? paint;
        private StyleKey key;
        private int generation;
        private bool building;
        private int width, height;

        private readonly record struct StyleKey(float Scale, SKColor Color, SKTypeface Typeface, double TextScale);

        // Neither the application theme nor a long-lived resource may root a target or
        // its painter closure. An abandoned observer retires on the next notification.
        private sealed class Observer(Control target)
        {
            private readonly WeakReference<Control> owner = new(target);

            internal void Changed(object? sender, EventArgs args)
            {
                if (owner.TryGetTarget(out var control) && !control.Disposing && !control.IsDisposed)
                    control.InvalidateWatermark();
                else {
                    Theme.ThemeChanged -= Changed;
                    ThemeManager.Current.ThemeChanged -= Changed;
                    if (sender is Drawing.Brush brush) brush.Changed -= Changed;
                }
            }
        }

        internal WatermarkRenderer(Control target, WatermarkLayer layer)
        {
            Layer = layer;
            observer = new(target);
            if (layer.TextBrush is { } brush) brush.Changed += observer.Changed;
            Theme.ThemeChanged += observer.Changed;
            ThemeManager.Current.ThemeChanged += observer.Changed;
        }

        public void Dispose()
        {
            Theme.ThemeChanged -= observer.Changed;
            ThemeManager.Current.ThemeChanged -= observer.Changed;
            if (Layer.TextBrush is { } brush) brush.Changed -= observer.Changed;
            Clear();
        }

        private void Clear()
        {
            generation++;
            paint?.Dispose();
            paint = null;
            key = default;
        }

        internal void Invalidate(Control target)
        {
            Clear();
            target.Invalidate();
        }

        internal void Draw(Control target, SKCanvas canvas)
        {
            if (building || Layer.Opacity == 0) return;
            var scroll = target as ScrollableControl;
            var viewport = scroll?.NativeHostingViewport ?? target.ClientRectangle;
            // Respect custom client insets. ScrollableControl removes its scrollbars
            // separately, so apply trailing padding inside the remaining viewport.
            var padded = target.PaddedClientRectangle;
            var client = target.ClientRectangle;
            var clip = new SKRect(Math.Max(viewport.Left, padded.Left), Math.Max(viewport.Top, padded.Top),
                viewport.Right - Math.Max(0, client.Right - padded.Right),
                viewport.Bottom - Math.Max(0, client.Bottom - padded.Bottom));
            if (clip.Width <= 0 || clip.Height <= 0 || !canvas.LocalClipBounds.IntersectsWith(clip)) return;

            // Embedded surfaces already apply device density outside the logical control tree.
            float scale = (float)target.Scaling;
            if (!float.IsFinite(scale) || scale <= 0 || scale > 64) return;
            var style = target.CurrentStyle;
            var next = new StyleKey(scale, style.GetForegroundColor(), style.GetFont(), ThemeManager.Current.ActiveSnapshot?.TextScale ?? 1);
            var tile = Layer.TileSize;
            float periodX = tile.Width + (Layer.Repeat ? Layer.Gap.Width : 0);
            float periodY = tile.Height + (Layer.Repeat ? Layer.Gap.Height : 0);
            if (paint is null || next != key) {
                Clear();
                int version = generation;
                building = true;
                try {
                    var candidate = Build(next, periodX, periodY);
                    // A callback can replace, invalidate or retire this cache mid-build.
                    if (version != generation) { candidate.Dispose(); return; }
                    paint = candidate;
                    key = next;
                }
                finally { building = false; }
            }

            float dx = clip.Width - tile.Width * scale, dy = clip.Height - tile.Height * scale;
            float x = Layer.Alignment switch {
                ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => dx,
                ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => dx / 2,
                _ => 0
            };
            float y = Layer.Alignment switch {
                ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => dy,
                ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => dy / 2,
                _ => 0
            };
            var offset = Layer.ScrollWithContent ? scroll?.TouchScrollPosition ?? Point.Empty : Point.Empty;
            double left = x + ((double)Layer.Phase.X - offset.X) * scale;
            double top = y + ((double)Layer.Phase.Y - offset.Y) * scale;
            if (Layer.Repeat) {
                left %= periodX * scale;
                top %= periodY * scale;
            }
            int save = canvas.Save();
            try {
                canvas.ClipRect(clip);
                canvas.Translate(clip.Left + (float)left, clip.Top + (float)top);
                canvas.Scale(periodX * scale / width, periodY * scale / height);
                if (Layer.Repeat) canvas.DrawPaint(paint);
                else canvas.DrawRect(0, 0, width, height, paint);
            }
            finally { canvas.RestoreToCount(save); }
        }

        private SKPaint Build(StyleKey style, float periodX, float periodY)
        {
            // Bound the retained raster to 4 MiB. Restore the exact logical period at
            // composition, even for fractional scales and downsampled oversized cells.
            width = Math.Clamp((int)Math.Ceiling(periodX * style.Scale), 1, 1024);
            height = Math.Clamp((int)Math.Ceiling(periodY * style.Scale), 1, 1024);
            using var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(bitmap)) {
                canvas.Clear(SKColors.Transparent);
                canvas.Scale(width / periodX, height / periodY);
                var tile = SKRect.Create(Layer.TileSize.Width, Layer.TileSize.Height);
                canvas.ClipRect(tile);
                canvas.RotateDegrees(Layer.Rotation, tile.MidX, tile.MidY);
                if (Layer.Image is { } image) canvas.DrawImage(image, tile, new SKSamplingOptions(SKFilterMode.Linear));
                if (Layer.Painter is { } painter) {
                    int save = canvas.Save();
                    try { painter(canvas, tile); }
                    finally { canvas.RestoreToCount(save); }
                }
                DrawLines(canvas, tile, style);
                canvas.Flush();
            }
            bitmap.SetImmutable();
            using var imageTile = SKImage.FromBitmap(bitmap);
            using var shader = imageTile.ToShader(SKShaderTileMode.Repeat, SKShaderTileMode.Repeat);
            return new SKPaint { Shader = shader, Color = SKColors.White.WithAlpha((byte)Math.Round(255 * Layer.Opacity)) };
        }

        private void DrawLines(SKCanvas canvas, SKRect tile, StyleKey style)
        {
            bool first = !string.IsNullOrEmpty(Layer.Text), second = !string.IsNullOrEmpty(Layer.SecondaryText);
            if (!first && !second) return;
            using var brush = SkiaBrushPaintFactory.Create(Layer.TextBrush, tile, SKPaintStyle.Fill);
            using var fallback = brush is null ? new SKPaint { Color = style.Color, IsAntialias = true } : null;
            var ink = brush?.Paint ?? fallback!;
            float size = (float)Math.Clamp(Layer.FontSize * style.TextScale, 1, 512);
            using var font = new SKFont(style.Typeface, size);
            if (first) Line(Layer.Text!, tile.MidY - (second ? .4f * size : 0));
            if (second) {
                font.Size = size * .65f;
                Line(Layer.SecondaryText!, tile.MidY + (first ? .6f * size : 0));
            }

            void Line(string text, float center)
            {
                var metrics = font.Metrics;
                canvas.DrawText(text, tile.MidX, center - (metrics.Ascent + metrics.Descent) / 2, SKTextAlign.Center, font, ink);
            }
        }
    }
}
