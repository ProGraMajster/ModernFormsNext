using ModernFormsNext.Layout;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace ModernFormsNext.Renderers
{
    /// <summary>
    /// Renders a <see cref="LinkLabel"/> control.
    /// </summary>
    /// <remarks>
    /// This renderer is responsible for drawing:
    /// <list type="bullet">
    /// <item><description>The optional image inherited from <see cref="Label"/>.</description></item>
    /// <item><description>Normal text segments and linked text segments separately.</description></item>
    /// <item><description>Hover, active, visited, and disabled link colors.</description></item>
    /// <item><description>Optional underlines.</description></item>
    /// <item><description>Focus cues for the focused link.</description></item>
    /// </list>
    /// </remarks>
    public class LinkLabelRenderer : Renderer<LinkLabel>
    {
        /// <inheritdoc/>
        protected override void Render(LinkLabel control, PaintEventArgs e)
        {
            var layout = LayoutTextAndImage(control);

            DrawImage(control, e, layout);

            if (string.IsNullOrEmpty(control.Text))
                return;

            DrawTextRuns(control, e, layout);

            if (control.Selected && control.ShowFocusCues && control.FocusLink is not null)
            {
                foreach (var bounds in control.FocusLink.VisualBounds)
                    e.Canvas.DrawFocusRectangle(bounds);
            }
        }

        /// <summary>
        /// Performs hit testing and returns the link located at the given client point.
        /// </summary>
        /// <param name="control">The associated control.</param>
        /// <param name="location">The client location to test.</param>
        /// <returns>The matching link, or <see langword="null"/> if no link was found.</returns>
        public LinkLabel.Link? HitTest(LinkLabel control, Point location)
        {
            EnsureLayoutCache(control);
            return control.Links.FirstOrDefault(link => link.Contains(location));
        }

        private static LinkLabelTextLayout LayoutTextAndImage(LinkLabel control)
        {
            var layout = TextImageLayoutEngine.Layout(control);
            return new LinkLabelTextLayout(layout.TextBounds, layout.ImageBounds);
        }

        private static void DrawImage(LinkLabel control, PaintEventArgs e, LinkLabelTextLayout layout)
        {
            if ((control as IHaveTextAndImageAlign).GetImage() is SKBitmap image)
                e.Canvas.DrawBitmap(image, layout.ImageBounds, !control.Enabled);
        }

        private void DrawTextRuns(LinkLabel control, PaintEventArgs e, LinkLabelTextLayout layout)
        {
            EnsureLayoutCache(control);

            var decorations = TextDecorations.Resolve(control);
            using var paint = CreatePaint();
            using var font = CreateFont(control);
            var metrics = font.Metrics;
            var line_height = (float)Math.Ceiling(metrics.Descent - metrics.Ascent + metrics.Leading);
            var baseline_offset = -metrics.Ascent;

            var lines = BuildLines(control.Text ?? string.Empty);
            var line_rectangles = MeasureLines(font, lines, layout.TextBounds, line_height, control.TextAlign);

            for (var line_index = 0; line_index < lines.Count; line_index++)
            {
                var line = lines[line_index];
                var line_rect = line_rectangles[line_index];

                var x = line_rect.Left;
                var baseline = line_rect.Top + baseline_offset;
                int contentEnd = line.Text.AsSpan().TrimEnd().Length;

                for (var i = 0; i < line.Text.Length;)
                {
                    int characterLength = char.IsHighSurrogate(line.Text[i]) && i + 1 < line.Text.Length
                        && char.IsLowSurrogate(line.Text[i + 1]) ? 2 : 1;
                    var character = line.Text.Substring(i, characterLength);
                    var width = Math.Max(1f, font.MeasureText(character));

                    var text_index = line.Start + i;
                    var link = GetLinkAtIndex(control, text_index);
                    var bounds = Rectangle.Round(new RectangleF(x, line_rect.Top, width, line_height));

                    if (link is not null)
                    {
                        var color = control.ResolveLinkColor(link);
                        paint.Color = color;

                        e.Canvas.DrawText(character, x, baseline, SKTextAlign.Left, font, paint);

                        if (control.ShouldUnderline(link))
                        {
                            var underline_offset = Math.Max(1, control.LogicalToDeviceUnits(1));
                            var underline_y = bounds.Bottom - underline_offset;
                            // This renderer owns its character hit boxes. Preserve their exact
                            // advances and the default link-state path, including hover policy.
                            if (!link.Enabled || (decorations.UnderlineColor is null && decorations.UnderlineThickness is null))
                                e.Canvas.DrawLine((int)x, underline_y, (int)(x + width), underline_y, paint.Color);
                            else if (i < contentEnd)
                            {
                                paint.Color = decorations.UnderlineColor ?? color;
                                paint.StrokeWidth = (float)(decorations.UnderlineThickness ?? 1);
                                float y = Math.Min(underline_y, bounds.Bottom - paint.StrokeWidth / 2);
                                e.Canvas.DrawLine(x, y, x + width, y, paint);
                                paint.StrokeWidth = 0;
                            }
                        }
                    }
                    else
                    {
                        paint.Color = control.Enabled
                            ? (control.Style.ForegroundColor ?? Theme.ForegroundColor)
                            : Theme.ForegroundDisabledColor;

                        e.Canvas.DrawText(character, x, baseline, SKTextAlign.Left, font, paint);
                    }

                    x += width;
                    i += characterLength;
                }

            }
        }

        internal void EnsureLayoutCache(LinkLabel control)
        {
            if (!control.IsLayoutInvalidated)
                return;

            control.Links.ClearVisualBounds();

            using var font = CreateFont(control);
            var metrics = font.Metrics;
            var line_height = (float)Math.Ceiling(metrics.Descent - metrics.Ascent + metrics.Leading);

            var layout = LayoutTextAndImage(control);
            var lines = BuildLines(control.Text ?? string.Empty);
            var line_rectangles = MeasureLines(font, lines, layout.TextBounds, line_height, control.TextAlign);

            for (var line_index = 0; line_index < lines.Count; line_index++)
            {
                var line = lines[line_index];
                var line_rect = line_rectangles[line_index];

                var x = line_rect.Left;

                for (var i = 0; i < line.Text.Length;)
                {
                    int characterLength = char.IsHighSurrogate(line.Text[i]) && i + 1 < line.Text.Length
                        && char.IsLowSurrogate(line.Text[i + 1]) ? 2 : 1;
                    var character = line.Text.Substring(i, characterLength);
                    var width = Math.Max(1f, font.MeasureText(character));
                    var text_index = line.Start + i;

                    var link = GetLinkAtIndex(control, text_index);
                    if (link is not null)
                    {
                        var bounds = Rectangle.Round(new RectangleF(x, line_rect.Top, width, line_height));
                        link.AddVisualBounds(bounds);
                    }

                    x += width;
                    i += characterLength;
                }

            }

            control.ValidateLayout();
        }

        private static SKPaint CreatePaint()
        {
            return new SKPaint
            {
                IsAntialias = true
            };
        }

        private static SKFont CreateFont(LinkLabel control) =>
            new SKFont(
                control.CurrentStyle.GetFont(),
                control.LogicalToDeviceUnits(control.CurrentStyle.GetFontSize()));

        private readonly record struct TextLine(string Text, int Start);

        private static List<TextLine> BuildLines(string text)
        {
            var lines = new List<TextLine>();
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '\n') continue;
                int end = i > start && text[i - 1] == '\r' ? i - 1 : i;
                lines.Add(new(text.Substring(start, end - start), start));
                start = i + 1;
            }
            lines.Add(new(text.Substring(start), start));
            return lines;
        }

        private static LinkLabel.Link? GetLinkAtIndex(LinkLabel control, int index)
        {
            foreach (var link in control.Links)
            {
                var end = (long)link.Start + link.Length;
                if (index >= link.Start && index < end)
                    return link;
            }

            return null;
        }

        private static List<RectangleF> MeasureLines(
            SKFont font,
            List<TextLine> lines,
            Rectangle available_bounds,
            float line_height,
            ContentAlignment alignment)
        {
            var result = new List<RectangleF>(lines.Count);

            var total_height = line_height * lines.Count;
            var start_y = alignment switch
            {
                ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => available_bounds.Top,
                ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => available_bounds.Top + ((available_bounds.Height - total_height) / 2f),
                _ => available_bounds.Bottom - total_height
            };

            for (var i = 0; i < lines.Count; i++)
            {
                var width = font.MeasureText(lines[i].Text);
                var x = alignment switch
                {
                    ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => available_bounds.Left + ((available_bounds.Width - width) / 2f),
                    ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => available_bounds.Right - width,
                    _ => available_bounds.Left
                };

                result.Add(new RectangleF(x, start_y + (i * line_height), width, line_height));
            }

            return result;
        }

        private readonly record struct LinkLabelTextLayout(Rectangle TextBounds, Rectangle ImageBounds);
    }
}
