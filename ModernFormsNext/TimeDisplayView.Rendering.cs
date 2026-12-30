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
    private string[]? previous;
    private float progress;
    private AnimationHandle? animation;
    private long animationVersion;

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
        animationVersion++;
        var handle = animation;
        animation = null;
        handle?.Cancel();
        if (previous is null) return;
        previous = null;
        Invalidate();
    }

    private void Flip(string[] old, long operation)
    {
        Settle();
        // Settling an earlier frame can raise Invalidated synchronously. A handler
        // may dispose, stop, or replace the run before the next flip is admitted.
        if (!IsCurrent(operation) || !motion || presentation != TimePresentation.Flip || old.Length != runs.Length ||
            HighContrast || AnimationScheduler.Default.Policy.ShouldCompleteImmediately) return;
        if (!IsCurrent(operation)) return;
        long version = ++animationVersion;
        previous = old;
        progress = 0;
        var handle = AnimationScheduler.Default.Start(this, "TimeFlip", value =>
        {
            if (version != animationVersion) return;
            progress = value;
            if (value >= 1) previous = null;
            Invalidate();
        }, new AnimationOptions { Duration = TimeSpan.FromMilliseconds(240) });
        if (version == animationVersion && IsCurrent(operation)) animation = handle;
        else handle.Cancel();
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
        // Numeric fields alternate with shaped literals. Literal digits must never
        // consume a digit cell or participate in an animation.
        Span<int> widths = stackalloc int[9];
        int width = 0;
        for (int i = 0; i < runs.Length; i++)
        {
            int size = (i & 1) != 0 ? cell * runs[i].Length : runs[i].Length == 0 ? 0 :
                (int)Math.Clamp(Math.Ceiling(TextMeasurer.MeasureText(runs[i], this).Width), 0, 1_000_000);
            widths[i] = size;
            width += size;
        }
        int x = box.Left + (box.Width - width) / 2;
        for (int i = 0; i < runs.Length; i++)
        {
            if ((i & 1) == 0)
            {
                if (widths[i] > 0 && x < box.Right && x + widths[i] > box.Left)
                    canvas.DrawTextCore(runs[i], style.GetFont(), font, new Rectangle(x, box.Top, widths[i], box.Height),
                        ink, ContentAlignment.MiddleCenter, maxLines: 1, fontStyle: style.GetFontStyle(),
                        letterSpacing: TextMeasurer.GetDeviceLetterSpacing(this), lineHeight: style.GetLineHeight());
                x += widths[i];
                continue;
            }
            for (int j = 0; j < runs[i].Length; j++, x += cell)
            {
                if (x >= box.Right || x + cell <= box.Left) continue;
                char digit = runs[i][j];
                Rectangle rect = new(x, box.Top + (box.Height - height) / 2, cell, height);
                using var saved = new SKAutoCanvasRestore(canvas, true);
                canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom));
                bool card = presentation == TimePresentation.Flip;
                var color = !contrast && Enabled && digitColor.HasValue ? digitColor.Value : card ? paper : ink;
                if (presentation == TimePresentation.Segmented)
                    DrawSegments(canvas, rect, digit - '0', paint, color);
                else if (card)
                {
                    paint.Style = SKPaintStyle.Fill;
                    paint.Color = contrast || !Enabled ? ink : cardColor ?? ink;
                    float gap = Math.Max(0.5f, cell / 20f);
                    var face = new SKRect(rect.Left + gap, rect.Top, rect.Right - gap, rect.Bottom);
                    canvas.DrawRoundRect(face, gap * 2, gap * 2, paint);
                    char old = previous is not null && previous[i].Length == runs[i].Length ? previous[i][j] : digit;
                    DrawCard(digit, old, rect, color);
                    paint.Color = paper;
                    canvas.DrawRect(rect.Left, rect.Top + height / 2f, cell, Math.Max(1, gap), paint);
                }
                else DrawGlyph(digit, rect, color);
            }
        }

        void DrawGlyph(char digit, Rectangle rect, SKColor color) =>
            canvas.DrawText(digit.ToString(), style.GetFont(), font, rect, color, ContentAlignment.MiddleCenter,
                maxLines: 1, fontStyle: style.GetFontStyle());

        void DrawCard(char current, char old, Rectangle rect, SKColor color)
        {
            if (contrast || old == current)
            {
                DrawGlyph(current, rect, color);
                return;
            }
            float mid = rect.Top + rect.Height / 2f;
            Half(current, true, 1);
            Half(old, false, 1);
            if (progress < .5f) Half(old, true, 1 - progress * 2);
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
