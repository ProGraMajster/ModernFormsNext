using System;
using System.Drawing;
using SkiaSharp;
using Topten.RichTextKit;

namespace ModernFormsNext
{
    /// <summary>
    /// A collection of extension methods to facilitate text drawing operations.
    /// </summary>
    public static class SkiaTextExtensions
    {
        private static TextPaintOptions CreateOptions () => new TextPaintOptions { Edging = SKFontEdging.SubpixelAntialias };

        /// <summary>
        /// Draws a string of text.
        /// </summary>
        /// <param name="canvas">Borrowed destination canvas in device coordinates.</param>
        /// <param name="text">Text to shape. Empty or whitespace-only input draws nothing.</param>
        /// <param name="bounds">Device rectangle for alignment and clipping.</param>
        /// <param name="control">Control supplying the active font, scale, foreground and line overrides.</param>
        /// <param name="alignment">Horizontal and vertical position within the bounds.</param>
        /// <param name="selectionStart">First selected code point, or -1 for no selection.</param>
        /// <param name="selectionEnd">Exclusive selection end, or -1 for no selection.</param>
        /// <param name="selectionColor">Selection background, or null for the theme color.</param>
        /// <param name="maxLines">Optional line limit. One uses single-line layout.</param>
        /// <param name="ellipsis">Whether to request an ellipsis when text overflows.</param>
        /// <remarks>Call on the control’s UI thread. Existing font flags enable the lines.
        /// <see cref="Control.UnderlineColor"/> and <see cref="Control.StrikethroughColor"/>
        /// affect paint only. The caller retains ownership of the canvas and control.</remarks>
        public static void DrawText (this SKCanvas canvas, string text, Rectangle bounds, Control control, ContentAlignment alignment, int selectionStart = -1, int selectionEnd = -1, SKColor? selectionColor = null, int? maxLines = null, bool ellipsis = false)
            => canvas.DrawTextCore (
                text,
                control.CurrentStyle.GetFont (),
                control.LogicalToDeviceUnits (control.CurrentStyle.GetFontSize ()),
                bounds,
                control.Enabled ? control.CurrentStyle.GetForegroundColor () : Theme.ForegroundDisabledColor,
                alignment,
                selectionStart,
                selectionEnd,
                selectionColor,
                maxLines,
                ellipsis,
                control.CurrentStyle.GetFontStyle (),
                control.Enabled ? control.EffectiveTextBrush : null,
                control.CurrentStyle.GetLineHeight(), TextMeasurer.GetDeviceLetterSpacing(control), owner: control);

        /// <summary>
        /// Draws a string of text.
        /// </summary>
        public static void DrawText (this SKCanvas canvas, string text, SKTypeface font, int fontSize, Rectangle bounds, SKColor color, ContentAlignment alignment, int selectionStart = -1, int selectionEnd = -1, SKColor? selectionColor = null, int? maxLines = null, bool ellipsis = false, FontStyle fontStyle = FontStyle.Regular)
            => canvas.DrawTextCore (text, font, fontSize, bounds, color, alignment, selectionStart, selectionEnd, selectionColor, maxLines, ellipsis, fontStyle, brush: null);

        internal static void DrawTextCore (this SKCanvas canvas, string text, SKTypeface font, int fontSize, Rectangle bounds, SKColor color, ContentAlignment alignment, int selectionStart = -1, int selectionEnd = -1, SKColor? selectionColor = null, int? maxLines = null, bool ellipsis = false, FontStyle fontStyle = FontStyle.Regular, Drawing.Brush? brush = null, double lineHeight = 1d, double letterSpacing = 0d, Control? owner = null, ControlStyle? style = null)
        {
            if (string.IsNullOrWhiteSpace (text))
                return;

            var tb = TextMeasurer.CreateTextBlock (text, font, fontSize, bounds.Size, TextMeasurer.GetTextAlign (alignment), brush is null ? color : SKColors.White, maxLines, ellipsis, fontStyle, lineHeight, letterSpacing);
            var location = bounds.Location;
            var vertical = TextMeasurer.GetVerticalAlign (alignment);

            if (vertical == SKTextAlign.Right)
                location.Y = bounds.Bottom - (int)tb.MeasuredHeight;
            else if (vertical == SKTextAlign.Center)
                location.Y += (bounds.Height - (int)tb.MeasuredHeight) / 2;

            var options = CreateOptions ();

            if (selectionStart >= 0 && selectionEnd >= 0 && selectionStart != selectionEnd) {
                options.Selection = new TextRange (selectionStart, selectionEnd);
                options.SelectionColor = selectionColor ?? Theme.TextSelectionBackgroundColor;
            }

            canvas.Save ();
            try {
                canvas.Clip (bounds);

                var decorations = (fontStyle & (FontStyle.Underline | FontStyle.Strikeout)) == 0
                    ? default : TextDecorations.Resolve(owner, style);
                var origin = new SKPoint(location.X, location.Y);
                if (brush is null) {
                    decorations.Paint(tb, canvas, origin, options);
                } else {
                    var layerBounds = bounds.ToSKRect ();

                    // Paint text into a temporary alpha mask, then fill that mask with the brush.
                    // This keeps gradient text support in the shared text path without changing
                    // individual renderers into shader-aware text renderers.
                    canvas.SaveLayer (layerBounds, null);

                    try {
                        decorations.Paint(tb, canvas, origin, options, brushMask: true);
                        SkiaExtensions.RenderBrushBackground (canvas, layerBounds, brush, color, SKBlendMode.SrcIn);
                    } finally {
                        canvas.Restore ();
                    }
                    decorations.DrawLines(tb, canvas, origin, options, explicitColors: true);
                }
            } finally {
                canvas.Restore ();
            }
        }

        /// <summary>
        /// Draws a block of text.
        /// </summary>
        public static void DrawTextBlock (this SKCanvas canvas, TextBlock block, Point location, TextSelection selection)
            => DrawTextBlock(canvas, block, location, selection, null);

        internal static void DrawTextBlock(this SKCanvas canvas, TextBlock block, Point location, TextSelection selection, Control? owner)
        {
            var options = CreateOptions ();

            if (!selection.IsEmpty ()) {
                options.Selection = new TextRange (selection.Start, selection.End);
                options.SelectionColor = selection.Color;
            }

            TextDecorations.Resolve(owner).Paint(block, canvas, new SKPoint(location.X, location.Y), options);
        }

        /// <summary>
        /// Draws a single line of text.
        /// </summary>
        /// <param name="canvas">Borrowed destination canvas in device coordinates.</param>
        /// <param name="text">Text to shape. Empty or whitespace-only input draws nothing.</param>
        /// <param name="bounds">Device rectangle for alignment and clipping.</param>
        /// <param name="control">Control supplying the active font, scale, foreground and line overrides.</param>
        /// <param name="alignment">Horizontal and vertical position within the bounds.</param>
        /// <param name="ellipsis">Whether to request an ellipsis when text overflows.</param>
        /// <remarks>Call on the control’s UI thread. Existing font flags enable the lines.
        /// <see cref="Control.UnderlineColor"/> and <see cref="Control.StrikethroughColor"/>
        /// affect paint only. The caller retains ownership of the canvas and control.</remarks>
        public static void DrawTextLine (this SKCanvas canvas, string text, Rectangle bounds, Control control, ContentAlignment alignment, bool ellipsis = false)
            => canvas.DrawTextCore (
                text,
                control.CurrentStyle.GetFont (),
                control.LogicalToDeviceUnits (control.CurrentStyle.GetFontSize ()),
                bounds,
                control.Enabled ? control.CurrentStyle.GetForegroundColor () : Theme.ForegroundDisabledColor,
                alignment,
                maxLines: 1,
                ellipsis: ellipsis,
                fontStyle: control.CurrentStyle.GetFontStyle (),
                brush: control.Enabled ? control.EffectiveTextBrush : null,
                lineHeight: control.CurrentStyle.GetLineHeight(), letterSpacing: TextMeasurer.GetDeviceLetterSpacing(control), owner: control);
    }
}
