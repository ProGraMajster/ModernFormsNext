using ModernFormsNext.Animations;
using ModernFormsNext.Layout;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;
using SkiaSharp;

namespace ModernFormsNext.Renderers;

internal sealed class HyperlinkButtonRenderer : Renderer<HyperlinkButton>, IRenderTextAndImage
{
    public int ImageTextMargin => 4;

    protected override void Render(HyperlinkButton control, PaintEventArgs e)
    {
        var layout = TextImageLayoutEngine.Layout(control);
        var colors = AvaloniaGlobals.GetService<IPlatformSettings>()?.GetColorValues();
        bool contrast = colors?.ContrastPreference == ColorContrastPreference.High;
        if (contrast && colors?.BackgroundColor is { } back)
            e.Canvas.FillRectangle(control.ClientRectangle, new SKColor(back.R, back.G, back.B, back.A));

        if (((IHaveTextAndImageAlign)control).GetImage() is SKBitmap image)
            e.Canvas.DrawBitmap(image, layout.ImageBounds, !control.Enabled);
        if (string.IsNullOrEmpty(control.Text)) return;

        var style = control.CurrentStyle;
        var color = !control.Enabled ? Theme.ForegroundDisabledColor
            : control.VisualState == VisualState.Pressed ? Theme.AccentColor2
            : control.LinkVisited ? (control.VisitedLinkColor == SKColor.Empty ? SKColors.Purple : control.VisitedLinkColor)
            : control.IsHovering ? Theme.AccentColor2 : style.GetForegroundColor();
        if (contrast && colors?.ForegroundColor is { } fore)
            color = new SKColor(fore.R, fore.G, fore.B, fore.A);

        var fontStyle = style.GetFontStyle() & ~FontStyle.Underline;
        bool underline = control.LinkBehavior switch
        {
            LinkBehavior.NeverUnderline => false,
            LinkBehavior.HoverUnderline => control.IsHovering,
            _ => true // Match LinkLabel for SystemDefault and unknown values.
        };
        if (contrast || underline)
            fontStyle |= FontStyle.Underline;

        e.Canvas.DrawTextCore(control.Text, style.GetFont(), control.LogicalToDeviceUnits(style.GetFontSize()),
            layout.TextBounds, color, control.TextAlign, maxLines: 1, ellipsis: control.AutoEllipsis,
            fontStyle: fontStyle, lineHeight: style.GetLineHeight(), letterSpacing: TextMeasurer.GetDeviceLetterSpacing(control));
    }
}
