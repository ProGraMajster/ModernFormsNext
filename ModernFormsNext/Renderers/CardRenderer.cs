using ModernFormsNext.Animations;
using System.Drawing;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.Renderers;

/// <summary>Paints the optional heading and interaction cues before normal child composition.</summary>
public class CardRenderer : Renderer<Card>
{
    /// <inheritdoc/>
    protected override void Render(Card control, PaintEventArgs e)
    {
        var area = control.HeaderArea;
        var canvas = e.Canvas;
        int Px(int logical) => e.LogicalToDeviceUnits(logical);
        int radius = Px(control.CurrentStyle.Border.GetRadius());
        int width = control.ScaledWidth, height = control.ScaledHeight;
        if (width <= 0 || height <= 0) return;
        var header = control.MeasureHeader(area.Width);
        if (header.Height > 0 && area.Width > 0)
        {
            bool rtl = control.RightToLeft == RightToLeft.Yes;
            var align = rtl ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
            canvas.Save();
            try
            {
                // Clip only the borrowed artwork and text. Focused descendants and the
                // parent's shadow pass must never inherit this clip.
                using var clip = new SKRoundRect(new SKRect(0, 0, width, height), radius);
                canvas.ClipRoundRect(clip, SKClipOperation.Intersect, true);
                if (control.LeadingImage is { } image && header.Icon > 0)
                {
                    int x = rtl ? area.Right - header.Icon : area.Left;
                    float factor = (float)Px(header.Icon) / Math.Max(1, Math.Max(image.Width, image.Height));
                    canvas.DrawBitmap(image, SKRect.Create(Px(x), Px(area.Top), image.Width * factor, image.Height * factor), new SKSamplingOptions(SKFilterMode.Linear));
                }
                int left = Px(area.Left + (rtl ? 0 : header.Indent));
                int right = Px(area.Right - (rtl ? header.Indent : 0));
                int y = Px(area.Top);
                if (header.TitleHeight > 0)
                    canvas.DrawText(control.Text, new Rectangle(left, y, right - left, Px(header.TitleHeight)), control, align);
                if (header.SubtitleHeight > 0)
                    canvas.DrawText(control.Subtitle, new Rectangle(left, y + Px(header.TitleHeight), right - left, Px(header.SubtitleHeight)), control, align);
            }
            finally { canvas.Restore(); }
        }

        bool contrast = AvaloniaGlobals.GetService<IPlatformSettings>()?.GetColorValues().ContrastPreference == ColorContrastPreference.High;
        bool active = control.Interactive && control.CanInvoke;
        bool pressed = active && control.VisualState == VisualState.Pressed;
        bool focus = control.Interactive && control.Focused;
        if (!contrast && !control.IsSelected && !focus && !pressed && !(active && control.IsHovering)) return;
        float stroke = Px(pressed ? 3 : focus || control.IsSelected ? 2 : 1);
        if (Math.Min(width, height) <= stroke) return;
        using var paint = new SKPaint
        {
            IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = stroke,
            Color = contrast ? control.CurrentStyle.GetForegroundColor() : Theme.AccentColor
        };
        float inset = stroke / 2;
        canvas.DrawRoundRect(new SKRect(inset, inset, width - inset, height - inset), radius, radius, paint);
        if (focus && Math.Min(width, height) > 2 * Px(5))
        {
            inset = Px(5);
            paint.StrokeWidth = Px(1);
            canvas.DrawRoundRect(new SKRect(inset, inset, width - inset, height - inset),
                Math.Max(0, radius - inset), Math.Max(0, radius - inset), paint);
        }
    }
}
