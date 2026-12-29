using System;
using System.Drawing;
using System.Linq;
using SkiaSharp;
using Topten.RichTextKit;

namespace ModernFormsNext
{
    /// <summary>
    /// Provides functions for measuring text and related operations.
    /// </summary>
    /// <remarks>
    /// Use device pixels for text geometry. Convert logical values once at the target DPI.
    /// Access controls and theme resources on the UI thread. These queries do not invalidate
    /// a control, change focus or paint. Results depend on the available fonts and shaping engine.
    /// </remarks>
    /// <example>
    /// <code>
    /// var field = new Rectangle (37, 40, 320, 180);
    /// const string text = "ABCDE\nVWXYZ";
    /// var font = Theme.UIFont;
    /// const ModernFormsNext.ContentAlignment alignment = ModernFormsNext.ContentAlignment.BottomRight;
    /// var caret = TextMeasurer.GetCursorLocation (text, field, font, 20, field.Size, alignment, 7);
    /// var point = new Point (caret.Left, caret.Top + caret.Height / 2);
    /// var hit = TextMeasurer.HitTest (text, field, font, 20, field.Size, alignment, point);
    /// </code>
    /// </example>
    public static class TextMeasurer
    {
        internal static TextBlock CreateTextBlock (string text, SKTypeface font, int fontSize, Size maxSize, TextAlignment alignment = TextAlignment.Auto, SKColor color = new SKColor (), int? maxLines = null, bool ellipsis = false, FontStyle fontStyle = FontStyle.Regular, double lineHeight = 1d, double letterSpacing = 0d)
        {
            if (!double.IsFinite(lineHeight) || (float)lineHeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(lineHeight));
            if (!double.IsFinite(letterSpacing)) throw new ArgumentOutOfRangeException(nameof(letterSpacing));
            if (!float.IsFinite((float)(lineHeight * fontSize * Math.Max(1, text.Length))) ||
                !float.IsFinite((float)(letterSpacing * Math.Max(1, text.Length))))
                throw new ArgumentOutOfRangeException(nameof(lineHeight), "Text metrics exceed the finite shaping coordinate range.");
            if (maxLines == 1) {
                text = text.Replace ("\n\r", "»");
                text = text.Replace ("\n", "»");
                text = text.Replace ("\r", "»");
            }

            var tb = new TextBlock {
                MaxWidth = maxLines.GetValueOrDefault () == 1 || maxSize.Width == int.MaxValue ? (float?)null : maxSize.Width,
                MaxHeight = maxSize.Height == int.MaxValue ? (int?)null : maxSize.Height,
                Alignment = alignment,
                MaxLines = maxLines,
                EllipsisEnabled = ellipsis,
            };

            var styleNormal = new Style {
                FontFamily = font.FamilyName,
                FontSize = fontSize,
                LineHeight = (float)lineHeight,
                LetterSpacing = (float)letterSpacing,
                TextColor = color,
                FontWeight = fontStyle.HasFlag(FontStyle.Bold) ? (int)SKFontStyleWeight.Bold : font.FontWeight,
                FontItalic = fontStyle.HasFlag(FontStyle.Italic) || font.FontSlant is SKFontStyleSlant.Italic or SKFontStyleSlant.Oblique,
                Underline = fontStyle.HasFlag(FontStyle.Underline) ? UnderlineStyle.Solid : UnderlineStyle.None,
                StrikeThrough = fontStyle.HasFlag(FontStyle.Strikeout) ? StrikeThroughStyle.Solid : StrikeThroughStyle.None
            };

            tb.AddText (text, styleNormal);

            // Above, for a single line, we did not limit the width, and we need to fix it here
            // - If it fits, we need to set MaxWidth so Left/Center/Right alignment will work
            // - If it doesn't fit and we need an ellipsis, set MaxWidth to trigger the ellipsis
            if (maxLines.GetValueOrDefault () == 1) {
                // An unlimited measurement has no field to align against. Passing the sentinel
                // through as a float would move centered/right-aligned text billions of pixels.
                if (maxSize.Width != int.MaxValue && (tb.MeasuredWidth <= maxSize.Width || ellipsis))
                    tb.MaxWidth = maxSize.Width;
            } else if (maxLines.GetValueOrDefault () == 0) {
                if (tb.Lines.LastOrDefault ()?.Runs.Count > 1 && !ellipsis)
                    tb.MaxHeight *= 2;
            }

            return tb;
        }

        /// <summary>
        /// Finds the next word separator in the specified text.
        /// </summary>
        public static int FindNextSeparator (string text, int start, bool forward)
        {
            var len = text.Length;

            if (forward) {
                for (var i = start + 1; i < len; i++) {
                    if (IsWordSeparator (text[i]))
                        return i + 1;
                }

                return len;
            } else {
                for (var i = start - 1; i > 0; i--) {
                    if (IsWordSeparator (text[i - 1]))
                        return i;
                }

                return 0;
            }
        }

        /// <summary>
        /// Gets the caret rectangle for a Unicode code point position in an aligned string.
        /// </summary>
        /// <param name="text">Text to shape. Empty or null text uses a placeholder for caret height.</param>
        /// <param name="bounds">Placement rectangle in client device pixels. Its height controls vertical alignment.</param>
        /// <param name="font">A live typeface owned by the caller.</param>
        /// <param name="fontSize">Positive font size in device pixels.</param>
        /// <param name="maxSize">Nonnegative shaping limits in device pixels. Width controls wrapping and
        /// horizontal alignment, and height limits lines. Zero is finite. Use <see cref="int.MaxValue"/>
        /// for an unlimited dimension or pass <c>bounds.Size</c> to match regular explicit-font drawing.</param>
        /// <param name="alignment">Horizontal line alignment and vertical placement of the entire measured block.</param>
        /// <param name="codePoint">Zero-based insertion position in code points, including the end of the text.</param>
        /// <param name="maxLines">Optional positive line limit. The default is no line count limit.
        /// One replaces line breaks with markers and leaves overflowing text at its natural width.</param>
        /// <returns>The unclipped client rectangle in device pixels, or <see cref="Rectangle.Empty"/>
        /// if the layout has no line or the shaper rejects the position.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="font"/> is null.</exception>
        /// <remarks>
        /// The entire measured block moves with the field. Pass a point halfway down a visible caret
        /// to <see cref="HitTest"/> with the same layout inputs. Multiple code points can share a
        /// visual stop, particularly at cluster and direction boundaries.
        /// </remarks>
        public static Rectangle GetCursorLocation (string text, Rectangle bounds, SKTypeface font, int fontSize, Size maxSize, ContentAlignment alignment, int codePoint, int? maxLines = null)
        {
            ArgumentNullException.ThrowIfNull (font);
            // Preserve the empty-text height fallback. Whitespace has real advances and caret stops.
            if (string.IsNullOrEmpty (text))
                text = "l";

            var tb = CreateTextBlock (text, font, fontSize, maxSize, GetTextAlign (alignment), maxLines: maxLines);

            // With an explicit line limit, shaping can still be lazy (for example, one
            // unlimited line). Resolve the lines before asking RichTextKit for a caret.
            if (tb.Lines.Count == 0)
                return Rectangle.Empty;

            try {
                var caret_rect = tb.GetCaretInfo (new CaretPosition (codePoint)).CaretRectangle;
                // Missing positions can return an empty rectangle instead of throwing.
                if (caret_rect.Height <= 0)
                    return Rectangle.Empty;

                var origin = GetTextOrigin (tb, bounds, alignment);
                // Truncating a fractional line start can put the caret's first pixel on the
                // previous line. Round inward at both edges, retaining a pixel for tiny fonts.
                var top = (int)MathF.Ceiling (caret_rect.Top);
                var height = Math.Max (1, (int)caret_rect.Bottom - top);
                return new Rectangle (origin.X + (int)caret_rect.Left, origin.Y + top,
                    (int)caret_rect.Width, height);
            } catch (ArgumentOutOfRangeException) {
                return Rectangle.Empty;
            }
        }

        /// <summary>
        /// Gets the cursor location at the specified code point.
        /// </summary>
        public static Rectangle GetCursorLocation (TextBlock block, Point location, int codePoint, int fontSize)
        {
            // If there isn't any text the cursor height will be 0, so return a best effort based on font size
            if (block.MeasuredHeight == 0)
                return new Rectangle (location.X, location.Y + 1, 0, fontSize + 2);

            try {
                var caret_rect = block.GetCaretInfo (new CaretPosition (codePoint)).CaretRectangle;

                return new Rectangle (location.X + (int)caret_rect.Left, location.Y + (int)caret_rect.Top + 1, (int)caret_rect.Width, (int)caret_rect.Height - 2);
            } catch (ArgumentOutOfRangeException) {
                return Rectangle.Empty;
            }
        }

        /// <summary>
        /// Gets the maximum carent index of the specified text.
        /// </summary>
        public static int GetMaxCaretIndex (string text)
        {
            var tb = new TextBlock ();

            tb.AddText (text, new Style ());

            return tb.CaretIndicies[tb.CaretIndicies.Count - 1];
        }

        internal static TextAlignment GetTextAlign (ContentAlignment alignment)
        {
            switch (alignment) {
                case ContentAlignment.TopLeft:
                case ContentAlignment.MiddleLeft:
                case ContentAlignment.BottomLeft:
                    return TextAlignment.Left;
                case ContentAlignment.TopCenter:
                case ContentAlignment.MiddleCenter:
                case ContentAlignment.BottomCenter:
                    return TextAlignment.Center;
                default:
                    return TextAlignment.Right;
            }
        }

        // RichTextKit already aligns each line horizontally. Move the entire block vertically
        // so painting and input use the same pixel rounding and retain each line's local offset.
        internal static Point GetTextOrigin (TextBlock tb, Rectangle bounds, ContentAlignment alignment)
        {
            var location = bounds.Location;
            var vertical = GetVerticalAlign (alignment);

            if (vertical == SKTextAlign.Right)
                location.Y = bounds.Bottom - (int)tb.MeasuredHeight;
            else if (vertical == SKTextAlign.Center)
                location.Y += (bounds.Height - (int)tb.MeasuredHeight) / 2;

            return location;
        }

        internal static SKTextAlign GetVerticalAlign (ContentAlignment alignment)
        {
            // We are reusing Left, Center, Right as Top, Center, Bottom
            switch (alignment) {
                case ContentAlignment.TopLeft:
                case ContentAlignment.TopCenter:
                case ContentAlignment.TopRight:
                    return SKTextAlign.Left;
                case ContentAlignment.MiddleLeft:
                case ContentAlignment.MiddleCenter:
                case ContentAlignment.MiddleRight:
                    return SKTextAlign.Center;
                default:
                    return SKTextAlign.Right;
            }
        }

        /// <summary>
        /// Locates a client point in the aligned text block used for caret positioning.
        /// </summary>
        /// <param name="text">Non-null text to shape.</param>
        /// <param name="bounds">Placement rectangle in client device pixels. Its height controls vertical alignment.</param>
        /// <param name="font">A live typeface owned by the caller.</param>
        /// <param name="fontSize">Positive font size in device pixels.</param>
        /// <param name="maxSize">Nonnegative shaping limits in device pixels. Width controls wrapping and
        /// horizontal alignment, and height limits lines. Zero is finite. Use <see cref="int.MaxValue"/>
        /// for an unlimited dimension or pass <c>bounds.Size</c> to match regular explicit-font drawing.</param>
        /// <param name="alignment">Horizontal line alignment and vertical placement of the entire measured block.</param>
        /// <param name="location">Point in the same client device pixels as <paramref name="bounds"/>.</param>
        /// <param name="maxLines">Optional positive line limit. The default is no line count limit.
        /// One replaces line breaks with markers and leaves overflowing text at its natural width.</param>
        /// <returns>The shaping engine's hit details, including the nearest Unicode code point
        /// position in <see cref="HitTestResult.ClosestCodePointIndex"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="font"/> is null.</exception>
        /// <remarks>
        /// Do not subtract the field origin or alignment yourself. Outside points are passed to the
        /// layout without clipping. Check the field first if only visible content accepts input.
        /// Indices refer to shaped text and can differ from UTF-16 offsets.
        /// </remarks>
        public static HitTestResult HitTest (string text, Rectangle bounds, SKTypeface font, int fontSize, Size maxSize, ContentAlignment alignment, Point location, int? maxLines = null)
        {
            ArgumentNullException.ThrowIfNull (text);
            ArgumentNullException.ThrowIfNull (font);
            var tb = CreateTextBlock (text, font, fontSize, maxSize, GetTextAlign (alignment), maxLines: maxLines);

            var origin = GetTextOrigin (tb, bounds, alignment);
            return tb.HitTest (location.X - origin.X, location.Y - origin.Y);
        }

        /// <summary>
        /// Determines if the specified character is a word separator.
        /// </summary>
        public static bool IsWordSeparator (char c)
        {
            switch (c) {
                case ' ':
                case '\t':
                case '(':
                case ')':
                case '\r':
                case '\n':
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Provides the default unlimited shaping size, with both dimensions set to <see cref="int.MaxValue"/>.
        /// </summary>
        public static Size MaxSize = new Size (int.MaxValue, int.MaxValue);

        /// <summary>
        /// Measures the specified text using font characteristics from the provided control.
        /// </summary>
        /// <remarks>
        /// Returns the natural size in device pixels, with explicit line breaks but no width or
        /// height constraint. Uses the control's current style and DPI; call on its UI thread.
        /// To measure wrapping inside a field, use the overload accepting a maximum size.
        /// </remarks>
        public static SKSize MeasureText (string text, Control control)
            => MeasureText (text, control, new Size (int.MaxValue, int.MaxValue));

        /// <summary>
        /// Measures the specified text using font characteristics from the provided control.
        /// </summary>
        /// <remarks>
        /// <paramref name="maxSize"/> is in device pixels; <see cref="int.MaxValue"/> means
        /// unlimited in that dimension. Uses the current style and DPI on the control's UI thread.
        /// </remarks>
        public static SKSize MeasureText (string text, Control control, Size maxSize)
        {
            if (!text.HasValue()) return SKSize.Empty;
            var style = control.CurrentStyle;
            var block = CreateTextBlock(text, style.GetFont(), control.LogicalToDeviceUnits(style.GetFontSize()),
                maxSize, fontStyle: style.GetFontStyle(), lineHeight: style.GetLineHeight(),
                letterSpacing: GetDeviceLetterSpacing(control));
            return new SKSize(block.MeasuredWidth, block.MeasuredHeight);
        }

        // Preserve fractional logical spacing: the integer coordinate helper would round small
        // values away and make measurement disagree with rendering at fractional DPI.
        internal static double GetDeviceLetterSpacing(Control control)
        {
            double spacing = control.CurrentStyle.GetLetterSpacing() * control.Scaling;
            if (!double.IsFinite(spacing) || !float.IsFinite((float)spacing)) throw new ArgumentOutOfRangeException(nameof(control), "Scaled letter spacing must be finite.");
            return spacing;
        }

        /// <summary>
        /// Measures the specified text using the provided font characteristics.
        /// </summary>
        /// <remarks>
        /// Returns the natural size in device pixels, with explicit line breaks but no width or
        /// height constraint. <paramref name="fontSize"/> is in device pixels. The caller retains
        /// ownership of <paramref name="font"/>. Use the maximum-size overload for wrapping.
        /// </remarks>
        public static SKSize MeasureText (string text, SKTypeface font, int fontSize)
            => MeasureText (text, font, fontSize, new Size (int.MaxValue, int.MaxValue));

        /// <summary>
        /// Measures the specified text using the provided font characteristics.
        /// </summary>
        /// <remarks>
        /// The font size and maximum size are in device pixels. <see cref="int.MaxValue"/> means
        /// unlimited in that dimension. The caller retains ownership of <paramref name="font"/>.
        /// </remarks>
        public static SKSize MeasureText (string text, SKTypeface font, int fontSize, Size maxSize, FontStyle fontStyle = FontStyle.Regular)
        {
            if (!text.HasValue ())
                return SKSize.Empty;

            var tb = CreateTextBlock (text, font, fontSize, maxSize, fontStyle: fontStyle);

            return new SKSize (tb.MeasuredWidth, tb.MeasuredHeight);
        }
    }
}
