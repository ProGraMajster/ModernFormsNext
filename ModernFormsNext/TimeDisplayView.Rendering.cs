using System.ComponentModel;
using System.Drawing;
using ModernFormsNext.Animations;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Selects the visual representation of a time display without changing its value.</summary>
public enum TimePresentation
{
    /// <summary>Aligned text in the current font.</summary>
    Text,
    /// <summary>Split cards with an optional folding transition.</summary>
    Flip,
    /// <summary>Seven strokes per digit. Labels retain the current font.</summary>
    Segmented
}

public abstract partial class TimeDisplayView
{
    private TimePresentation presentation;
    private int digitWidth;
    private SKColor? digitColor, cardColor;
    private bool motion = true;
    private string? previous;
    private float progress;
    private AnimationHandle? animation;

    /// <inheritdoc/>
    protected override Size DefaultSize => new(220, 48);

    /// <summary>Gets or sets the drawing style. Defaults to plain text.</summary>
    /// <exception cref="InvalidEnumArgumentException">The value is undefined.</exception>
    [DefaultValue(TimePresentation.Text)]
    public TimePresentation Presentation
    {
        get => presentation;
        set
        {
            if (!Enum.IsDefined(value)) throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(TimePresentation));
            presentation = value;
            Settle();
            Invalidate();
        }
    }

    /// <summary>Gets or sets the digit cell width in logical pixels. Zero follows the font. Narrow cells clip.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The width is outside 0 through 1024.</exception>
    [DefaultValue(0)]
    public int DigitWidth
    {
        get => digitWidth;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1024);
            digitWidth = value;
            Invalidate();
        }
    }

    /// <summary>Gets or sets the digit ink. Null uses theme foreground or inverted card ink. Ignored in high contrast.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKColor? DigitColor
    {
        get => digitColor;
        set { digitColor = value; Invalidate(); }
    }

    /// <summary>Gets or sets the flip card fill. Null uses theme foreground. Ignored in high contrast.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SKColor? CardColor
    {
        get => cardColor;
        set { cardColor = value; Invalidate(); }
    }

    /// <summary>Gets or sets whether changed digits can flip. Defaults to true, subject to system and animation policy.</summary>
    [DefaultValue(true)]
    public bool MotionEnabled
    {
        get => motion;
        set { motion = value; if (!value) Settle(); }
    }

    internal bool IsFlipping => previous is not null;
    private bool HighContrast => settings?.GetColorValues().ContrastPreference == ColorContrastPreference.High;

    private void Settle()
    {
        var handle = animation;
        animation = null;
        handle?.Cancel();
        if (previous is null) return;
        previous = null;
        Invalidate();
    }

    private void Flip(string old)
    {
        Settle();
        if (!motion || presentation != TimePresentation.Flip || old.Length != DisplayText.Length ||
            HighContrast || AnimationScheduler.Default.Policy.ShouldCompleteImmediately) return;
        previous = old;
        progress = 0;
        animation = AnimationScheduler.Default.Start(this, "TimeFlip", value =>
        {
            progress = value;
            if (value >= 1) previous = null;
            Invalidate();
        }, new AnimationOptions { Duration = TimeSpan.FromMilliseconds(240) });
    }

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        var box = PaddedClientRectangle;
        if (box.Width > 0 && box.Height > 0)
        {
            using var saved = new SKAutoCanvasRestore(e.Canvas, true);
            e.Canvas.ClipRect(new SKRect(box.Left, box.Top, box.Right, box.Bottom));
            DrawTime(e.Canvas, box);
        }
        base.OnPaint(e);
    }

    private void DrawTime(SKCanvas canvas, Rectangle box)
    {
        var style = CurrentStyle;
        int font = LogicalToDeviceUnits(style.GetFontSize());
        int cell = Math.Max(1, digitWidth == 0 ? font : LogicalToDeviceUnits(digitWidth));
        int height = Math.Min(box.Height, Math.Max(1, font * 3 / 2));
        var colors = settings?.GetColorValues();
        bool contrast = colors?.ContrastPreference == ColorContrastPreference.High;
        var ink = Enabled ? style.GetForegroundColor() : Theme.ForegroundDisabledColor;
        var paper = style.GetBackgroundColor();
        if (contrast)
        {
            if (colors?.ForegroundColor is { } fg) ink = new SKColor(fg.R, fg.G, fg.B, fg.A);
            if (colors?.BackgroundColor is { } bg) paper = new SKColor(bg.R, bg.G, bg.B, bg.A);
            using var background = new SKPaint { Color = paper };
            canvas.DrawRect(box.X, box.Y, box.Width, box.Height, background);
        }
        using var paint = new SKPaint { IsAntialias = true };
        // Keep numeric order stable in RTL. Shape each intervening label as one run.
        int width = Layout(false, 0);
        Layout(true, box.Left + (box.Width - width) / 2);

        int Layout(bool draw, int x)
        {
            for (int i = 0; i < DisplayText.Length;)
            {
                if (char.IsAsciiDigit(DisplayText[i]))
                {
                    if (draw)
                    {
                        Rectangle rect = new(x, box.Top + (box.Height - height) / 2, cell, height);
                        using var saved = new SKAutoCanvasRestore(canvas, true);
                        canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom));
                        bool card = presentation == TimePresentation.Flip;
                        var color = !contrast && Enabled && digitColor.HasValue ? digitColor.Value : card ? paper : ink;
                        if (presentation == TimePresentation.Segmented)
                            DrawSegments(canvas, rect, DisplayText[i] - '0', paint, color);
                        else if (card)
                        {
                            paint.Style = SKPaintStyle.Fill;
                            paint.Color = contrast || !Enabled ? ink : cardColor ?? ink;
                            float gap = Math.Max(0.5f, cell / 20f);
                            canvas.DrawRoundRect(new SKRect(rect.Left + gap, rect.Top, rect.Right - gap, rect.Bottom), gap * 2, gap * 2, paint);
                            DrawCard(i, rect, color);
                            paint.Color = paper;
                            canvas.DrawRect(rect.Left, rect.Top + height / 2f, cell, Math.Max(1, gap), paint);
                        }
                        else DrawGlyph(DisplayText[i], rect, color);
                    }
                    x += cell;
                    i++;
                }
                else
                {
                    int start = i++;
                    while (i < DisplayText.Length && !char.IsAsciiDigit(DisplayText[i])) i++;
                    string label = DisplayText[start..i];
                    int size = (int)Math.Ceiling(TextMeasurer.MeasureText(label, this).Width);
                    if (draw) canvas.DrawText(label, style.GetFont(), font, new Rectangle(x, box.Top, size, box.Height),
                        ink, ContentAlignment.MiddleCenter, maxLines: 1, fontStyle: style.GetFontStyle());
                    x += size;
                }
            }
            return x;
        }

        void DrawGlyph(char digit, Rectangle rect, SKColor color) =>
            canvas.DrawText(digit.ToString(), style.GetFont(), font, rect, color, ContentAlignment.MiddleCenter,
                maxLines: 1, fontStyle: style.GetFontStyle());

        void DrawCard(int index, Rectangle rect, SKColor color)
        {
            char current = DisplayText[index];
            if (contrast || previous is null || previous[index] == current)
            {
                DrawGlyph(current, rect, color);
                return;
            }
            float mid = rect.Top + rect.Height / 2f;
            Half(current, true, 1);
            Half(previous[index], false, 1);
            if (progress < .5f) Half(previous[index], true, 1 - progress * 2);
            else Half(current, false, progress * 2 - 1);

            void Half(char digit, bool upper, float scale)
            {
                using var saved = new SKAutoCanvasRestore(canvas, true);
                canvas.Scale(1, scale, rect.Left, mid);
                var clip = new SKRect(rect.Left, upper ? rect.Top : mid, rect.Right, upper ? mid : rect.Bottom);
                canvas.ClipRect(clip);
                canvas.DrawRect(clip, paint);
                DrawGlyph(digit, rect, color);
            }
        }
    }

    private static void DrawSegments(SKCanvas canvas, Rectangle cell, int digit, SKPaint paint, SKColor color)
    {
        ReadOnlySpan<byte> masks = [0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f];
        int mask = masks[digit];
        float left = cell.Left + .18f * cell.Width, right = cell.Right - .18f * cell.Width;
        float top = cell.Top + .12f * cell.Height, bottom = cell.Bottom - .12f * cell.Height, mid = (top + bottom) / 2;
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = Math.Max(1, Math.Min(cell.Width, cell.Height) * .105f);
        paint.Color = color;
        if ((mask & 1) != 0) canvas.DrawLine(left, top, right, top, paint);
        if ((mask & 2) != 0) canvas.DrawLine(right, top, right, mid, paint);
        if ((mask & 4) != 0) canvas.DrawLine(right, mid, right, bottom, paint);
        if ((mask & 8) != 0) canvas.DrawLine(left, bottom, right, bottom, paint);
        if ((mask & 16) != 0) canvas.DrawLine(left, mid, left, bottom, paint);
        if ((mask & 32) != 0) canvas.DrawLine(left, top, left, mid, paint);
        if ((mask & 64) != 0) canvas.DrawLine(left, mid, right, mid, paint);
    }
}
