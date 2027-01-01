using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Renderers
{
    /// <summary>
    /// Represents a class that can render a StatusBar.
    /// </summary>
    public class StatusBarRenderer : Renderer<StatusBar>
    {
        /// <inheritdoc/>
        protected override void Render (StatusBar control, PaintEventArgs e)
        {
            if (!control.HasItems) {
                e.Canvas.DrawText (control.Text, control.PaddedClientRectangle, control, ContentAlignment.MiddleLeft, maxLines: 1);
                return;
            }

            var layout = control.Arrange();
            var focus = control.Focused && control.ShowFocusCues ? control.CurrentItem : null;
            var contrast = control.Contrast;
            var foreground = contrast?.ForegroundColor is { } fg ? new SKColor(fg.R, fg.G, fg.B) : control.CurrentStyle.GetForegroundColor();
            var background = contrast?.BackgroundColor is { } bg ? new SKColor(bg.R, bg.G, bg.B) : control.CurrentStyle.GetBackgroundColor();
            int fontSize = control.ItemFontSize;
            foreach (var (item, bounds) in layout.Slots) {
                using var save = new SKAutoCanvasRestore(e.Canvas);
                e.Canvas.ClipRect(new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
                bool invert = contrast != null && control.IsHovered(item);
                var ink = invert ? background : foreground;
                if (contrast != null) e.Canvas.FillRectangle(bounds, invert ? foreground : background);
                if (item.Separator) {
                    e.Canvas.FillRectangle(bounds.Left + bounds.Width / 2, bounds.Top,
                        Math.Max(1, e.LogicalToDeviceUnits(1)), bounds.Height, ink);
                    continue;
                }
                if (contrast == null && control.IsHovered(item)) e.Canvas.FillRectangle(bounds, Theme.ControlHighlightLowColor);
                var text = bounds;
                int inset = Math.Min(bounds.Width / 4, e.LogicalToDeviceUnits(3));
                text.Inflate(-inset, 0);
                if (item.Indicator is { } progress) {
                    int height = Math.Min(text.Height, Math.Max(1, e.LogicalToDeviceUnits(3)));
                    var track = new Rectangle(text.Left, text.Bottom - height, text.Width, height);
                    e.Canvas.FillRectangle(track, Theme.ControlHighlightLowColor);
                    ProgressBarRenderer.DrawFill(progress, e, track, item.EffectiveEnabled, layout.Rtl, contrast == null ? null : ink);
                    text.Height -= height;
                }
                if (item.Image is { } image && image.Handle != IntPtr.Zero && text.Height > 0) {
                    int size = Math.Min(Math.Min(text.Height, text.Width), e.LogicalToDeviceUnits(16));
                    var icon = new Rectangle(layout.Rtl ? text.Right - size : text.Left,
                        text.Top + (text.Height - size) / 2, size, size);
                    e.Canvas.DrawBitmap(image, icon, !item.EffectiveEnabled);
                    if (!layout.Rtl) text.X += size + inset;
                    text.Width -= size + inset;
                }
                if (text.Width > 0 && text.Height > 0 && item.Text.Length != 0) {
                    var alignment = control.IsMore(item) || item.Alignment == StatusBarAlignment.Center
                        ? ContentAlignment.MiddleCenter
                        : (item.Alignment == StatusBarAlignment.End) != layout.Rtl
                            ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
                    var style = control.CurrentStyle;
                    // RichTextKit can omit the first line entirely when its metrics exceed
                    // MaxHeight. Lay out a full line around the same midpoint, then clip
                    // to the actual caption area so the icon and progress remain intact.
                    using var caption = new SKAutoCanvasRestore(e.Canvas);
                    e.Canvas.ClipRect(new SKRect(text.Left, text.Top, text.Right, text.Bottom));
                    text.Inflate(0, fontSize);
                    e.Canvas.DrawTextCore(item.Text, style.GetFont(), fontSize, text,
                        item.EffectiveEnabled || contrast != null ? ink : Theme.ForegroundDisabledColor,
                        alignment, maxLines: 1, ellipsis: true, fontStyle: style.GetFontStyle(),
                        brush: item.EffectiveEnabled && contrast == null ? control.EffectiveTextBrush : null,
                        lineHeight: style.GetLineHeight(), letterSpacing: TextMeasurer.GetDeviceLetterSpacing(control));
                }
                if (item == focus && bounds.Width > 2 && bounds.Height > 2)
                    e.Canvas.DrawFocusRectangle(bounds, 1);
            }
        }
    }
}
