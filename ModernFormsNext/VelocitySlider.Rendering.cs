using System;
using System.ComponentModel;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;
using Rectangle = System.Drawing.Rectangle;

namespace ModernFormsNext;

public sealed partial class VelocitySlider
{
    /// <summary>Gets or sets the thumb color. Null follows the theme. Changes repaint immediately.</summary>
    [DefaultValue(null)]
    public SKColor? ThumbColor
    {
        get;
        set { if (field != value) { field = value; Invalidate(); } }
    }

    /// <summary>Gets or sets the track color. Null follows the theme. Changes repaint immediately.</summary>
    [DefaultValue(null)]
    public SKColor? TrackColor
    {
        get;
        set { if (field != value) { field = value; Invalidate(); } }
    }

    /// <summary>Gets or sets the center tick color. Null follows the theme. Changes repaint immediately.</summary>
    [DefaultValue(null)]
    public SKColor? CenterColor
    {
        get;
        set { if (field != value) { field = value; Invalidate(); } }
    }

    /// <summary>Gets or sets the positive fill color. Null follows the theme. Changes repaint immediately.</summary>
    [DefaultValue(null)]
    public SKColor? PositiveColor
    {
        get;
        set { if (field != value) { field = value; Invalidate(); } }
    }

    /// <summary>Gets or sets the negative fill color. Null follows the theme. Changes repaint immediately.</summary>
    [DefaultValue(null)]
    public SKColor? NegativeColor
    {
        get;
        set { if (field != value) { field = value; Invalidate(); } }
    }

    internal double ThumbPosition => displacement;

    /// <inheritdoc/>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (ScaledWidth < 2 || ScaledHeight < 2) return;
        var colors = AvaloniaGlobals.GetService<IPlatformSettings>()?.GetColorValues();
        bool contrast = colors?.ContrastPreference == ColorContrastPreference.High;
        var foreground = contrast && colors?.ForegroundColor is { } fg
            ? new SKColor(fg.R, fg.G, fg.B, fg.A) : Theme.ForegroundColor;
        var background = contrast && colors?.BackgroundColor is { } bg
            ? new SKColor(bg.R, bg.G, bg.B, bg.A) : Theme.BackgroundColor;
        if (contrast) e.Canvas.FillRectangle(ClientRectangle, background);
        SKColor Ink(SKColor color) => contrast ? foreground : Enabled ? color : Theme.ForegroundDisabledColor;
        int middle = Length / 2;
        int cross = (Horizontal ? ScaledHeight : ScaledWidth) / 2;
        int thumb = Thumb;
        int at = (int)Math.Round(Length / 2d + Direction * (Horizontal ? 1 : -1) * Travel * displacement);
        int line = Math.Max(1, LogicalToDeviceUnits(2));
        Rectangle Strip(int start, int length, int thickness) => Horizontal
            ? new(start, cross - thickness / 2, length, thickness)
            : new(cross - thickness / 2, start, thickness, length);
        e.Canvas.FillRectangle(Strip(thumb / 2, Length - thumb, line), Ink(TrackColor ?? Theme.BorderHighColor));
        if (at != middle)
        {
            var color = displacement < 0 ? NegativeColor ?? Theme.AccentColor2 : PositiveColor ?? Theme.AccentColor;
            e.Canvas.FillRectangle(Strip(Math.Min(at, middle), Math.Abs(at - middle), line * 2), Ink(color));
        }
        e.Canvas.FillRectangle(Strip(middle - line / 2, line, thumb), Ink(CenterColor ?? foreground));
        var bounds = Strip(at - thumb / 2, thumb, thumb);
        e.Canvas.FillRectangle(bounds, Ink(ThumbColor ?? (IsHovering ? Theme.AccentColor2 : Theme.AccentColor)));
        bounds.Width--;
        bounds.Height--;
        e.Canvas.DrawRectangle(bounds, contrast ? background : Ink(foreground));
        if (Selected && ShowFocusCues)
            e.Canvas.DrawRectangle(new Rectangle(0, 0, ScaledWidth - 1, ScaledHeight - 1), foreground);
    }
}
