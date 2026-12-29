using System;
using System.Collections.Generic;
using System.Drawing;

namespace ModernFormsNext.Renderers
{
    /// <summary>
    /// Renders a custom TrackBar control.
    /// </summary>
    /// <remarks>Use on the UI thread. Geometry uses device pixels relative to the control.
    /// Ticks sharing a pixel are painted once per visible side. The caller owns the canvas.</remarks>
    public class TrackBarRenderer : Renderer<TrackBar>
    {
        /// <inheritdoc/>
        protected override void Render(TrackBar control, PaintEventArgs e)
        {
            var track_bounds = GetTrackBounds(control, e);
            var thumb_bounds = GetThumbBounds(control, e);

            DrawTicks(control, e, track_bounds);
            DrawTrack(control, e, track_bounds);
            DrawThumb(control, e, thumb_bounds);

            if (control.Selected && control.ShowFocusCues)
            {
                var focus_bounds = control.ClientRectangle;
                focus_bounds.Width -= 1;
                focus_bounds.Height -= 1;
                e.Canvas.DrawRectangle(focus_bounds, Theme.AccentColor2);
            }
        }

        /// <summary>
        /// Gets the bounds of the drawn track line.
        /// </summary>
        /// <param name="control">The track bar to measure.</param>
        /// <returns>The track rectangle at the current scale.</returns>
        public Rectangle GetTrackBounds(TrackBar control)
            => GetTrackBounds(control, null);

        /// <summary>
        /// Gets the bounds of the thumb.
        /// </summary>
        /// <param name="control">The track bar to measure.</param>
        /// <returns>The thumb rectangle for the current value.</returns>
        public Rectangle GetThumbBounds(TrackBar control)
            => GetThumbBounds(control, null);

        /// <summary>
        /// Converts a point on the control into a value.
        /// </summary>
        /// <param name="control">The track bar to measure.</param>
        /// <param name="location">The pointer position in client pixels.</param>
        /// <returns>The bounded value before optional tick snapping.</returns>
        public int PositionToValue(TrackBar control, Point location)
        {
            var thumb_bounds = GetThumbBounds(control);
            return PositionToValueFromThumb(control, location, control.Orientation == Orientation.Horizontal ? thumb_bounds.Width / 2 : thumb_bounds.Height / 2);
        }

        /// <summary>
        /// Converts a point on the control into a value using the thumb drag offset.
        /// </summary>
        /// <param name="control">The track bar to measure.</param>
        /// <param name="location">The pointer position in client pixels.</param>
        /// <param name="dragOffsetFromThumbOrigin">Distance in pixels from the left or top of the thumb to the grab point.</param>
        /// <returns>The bounded value before optional tick snapping.</returns>
        public int PositionToValueFromThumb(TrackBar control, Point location, int dragOffsetFromThumbOrigin)
        {
            var track_bounds = GetTrackBounds(control);
            var thumb_size = GetThumbSize(control, null);

            if (control.Maximum <= control.Minimum)
                return control.Minimum;

            bool horizontal = control.Orientation == Orientation.Horizontal;
            int usable = GetTravel(horizontal, track_bounds, thumb_size);
            long position = horizontal
                ? (long)location.X - dragOffsetFromThumbOrigin - track_bounds.Left
                : (long)track_bounds.Top + usable + dragOffsetFromThumbOrigin - location.Y;
            long range = (long)control.Maximum - control.Minimum;
            long offset = Scale(Math.Clamp(position, 0, usable), range, usable);
            return (int)(control.Minimum + offset);
        }

        // At most one factor spans the unsigned 32-bit range. The other is a
        // pixel distance, so the product fits in Int64. Round exact ties to
        // even in either direction without losing precision near an endpoint.
        private static long Scale(long offset, long length, long span)
        {
            long result = Math.DivRem(offset * length, span, out long remainder);
            if (2 * remainder > span || (2 * remainder == span && result % 2 != 0))
                result++;

            return result;
        }

        private static int GetTravel(bool horizontal, Rectangle track, Size thumb)
            => Math.Max(1, horizontal ? track.Width - thumb.Width : track.Height - thumb.Height);

        private void DrawThumb(TrackBar control, PaintEventArgs e, Rectangle thumb_bounds)
        {
            var fill_color = !control.Enabled ? Theme.ControlMidHighColor
                : control.ThumbPressed ? Theme.AccentColor2
                : control.ThumbHovered ? Theme.AccentColor
                : Theme.ControlMidHighColor;

            var border_color = !control.Enabled ? Theme.ForegroundDisabledColor
                : control.ThumbPressed ? Theme.AccentColor2
                : Theme.BorderLowColor;

            var draw_bounds = thumb_bounds;
            draw_bounds.Width -= 1;
            draw_bounds.Height -= 1;

            e.Canvas.FillRectangle(draw_bounds, fill_color);
            e.Canvas.DrawRectangle(draw_bounds, border_color);
        }

        private void DrawTicks(TrackBar control, PaintEventArgs e, Rectangle track_bounds)
        {
            if (control.TickStyle == TickStyle.None || control.Maximum < control.Minimum)
                return;

            var tick_length = e.LogicalToDeviceUnits(4);
            var tick_color = control.Enabled ? Theme.ForegroundColor : Theme.ForegroundDisabledColor;

            foreach (var position in GetTickPositions(control, e, track_bounds))
            {
                if (control.Orientation == Orientation.Horizontal)
                {
                    if (control.TickStyle == TickStyle.TopLeft || control.TickStyle == TickStyle.Both)
                        e.Canvas.DrawLine(position, track_bounds.Top - tick_length - 1, position, track_bounds.Top - 1, tick_color);

                    if (control.TickStyle == TickStyle.BottomRight || control.TickStyle == TickStyle.Both)
                        e.Canvas.DrawLine(position, track_bounds.Bottom + 1, position, track_bounds.Bottom + tick_length + 1, tick_color);
                }
                else
                {
                    if (control.TickStyle == TickStyle.TopLeft || control.TickStyle == TickStyle.Both)
                        e.Canvas.DrawLine(track_bounds.Left - tick_length - 1, position, track_bounds.Left - 1, position, tick_color);

                    if (control.TickStyle == TickStyle.BottomRight || control.TickStyle == TickStyle.Both)
                        e.Canvas.DrawLine(track_bounds.Right + 1, position, track_bounds.Right + tick_length + 1, position, tick_color);
                }
            }
        }

        private void DrawTrack(TrackBar control, PaintEventArgs e, Rectangle track_bounds)
        {
            var track_color = control.Enabled ? Theme.ControlMidHighColor : Theme.ControlMidColor;
            var border_color = control.Enabled ? Theme.BorderLowColor : Theme.ForegroundDisabledColor;

            e.Canvas.FillRectangle(track_bounds, track_color);
            e.Canvas.DrawRectangle(track_bounds, border_color);
        }

        private Rectangle GetTrackBounds(TrackBar control, PaintEventArgs? e)
        {
            var client = control.ClientRectangle;
            var thumb_size = GetThumbSize(control, e);
            var track_thickness = e?.LogicalToDeviceUnits(4) ?? control.LogicalToDeviceUnits(4);

            if (control.Orientation == Orientation.Horizontal)
            {
                var x = thumb_size.Width / 2;
                var width = Math.Max(1, client.Width - thumb_size.Width);

                var y = (client.Height - track_thickness) / 2;
                return new Rectangle(x, y, width, track_thickness);
            }
            else
            {
                var y = thumb_size.Height / 2;
                var height = Math.Max(1, client.Height - thumb_size.Height);

                var x = (client.Width - track_thickness) / 2;
                return new Rectangle(x, y, track_thickness, height);
            }
        }

        private Rectangle GetThumbBounds(TrackBar control, PaintEventArgs? e)
        {
            var track_bounds = GetTrackBounds(control, e);
            var thumb_size = GetThumbSize(control, e);

            if (control.Maximum <= control.Minimum)
            {
                if (control.Orientation == Orientation.Horizontal)
                    return new Rectangle(track_bounds.Left, (control.ClientRectangle.Height - thumb_size.Height) / 2, thumb_size.Width, thumb_size.Height);

                return new Rectangle((control.ClientRectangle.Width - thumb_size.Width) / 2, track_bounds.Bottom - thumb_size.Height, thumb_size.Width, thumb_size.Height);
            }

            bool horizontal = control.Orientation == Orientation.Horizontal;
            int usable = GetTravel(horizontal, track_bounds, thumb_size);
            long offset = horizontal
                ? (long)control.Value - control.Minimum
                : (long)control.Maximum - control.Value;
            int pixel = (int)Scale(offset, usable, (long)control.Maximum - control.Minimum);

            return horizontal
                ? new Rectangle(track_bounds.Left + pixel, (control.ClientRectangle.Height - thumb_size.Height) / 2, thumb_size.Width, thumb_size.Height)
                : new Rectangle((control.ClientRectangle.Width - thumb_size.Width) / 2, track_bounds.Top + pixel, thumb_size.Width, thumb_size.Height);
        }

        private Size GetThumbSize(TrackBar control, PaintEventArgs? e)
        {
            var width = e?.LogicalToDeviceUnits(14) ?? control.LogicalToDeviceUnits(14);
            var height = e?.LogicalToDeviceUnits(20) ?? control.LogicalToDeviceUnits(20);

            return control.Orientation == Orientation.Horizontal
                ? new Size(width, height)
                : new Size(height, width);
        }

        internal IEnumerable<int> GetTickPositions(TrackBar control, PaintEventArgs e, Rectangle track_bounds)
        {
            var thumb = GetThumbSize(control, e);
            bool horizontal = control.Orientation == Orientation.Horizontal;
            int start = horizontal ? track_bounds.Left + thumb.Width / 2 : track_bounds.Top + thumb.Height / 2;
            // A scrolled control can be much larger than the canvas. Restrict
            // both dense and sparse iteration to its local clip along the axis.
            var clip = e.Canvas.LocalClipBounds;
            int usable = GetTravel(horizontal, track_bounds, thumb);
            int low = (int)Math.Max(0, Math.Floor(horizontal ? clip.Left : clip.Top) - start);
            int high = (int)Math.Min(usable, Math.Ceiling(horizontal ? clip.Right : clip.Bottom) - start);
            if (low > high)
                yield break;

            long range = (long)control.Maximum - control.Minimum;
            if (range == 0)
            {
                if (low == 0)
                    yield return start;
                yield break;
            }

            // Work in distance from the minimum, even on a vertical track.
            int first = horizontal ? low : usable - high;
            int last = horizontal ? high : usable - low;
            int frequency = control.TickFrequency;
            if ((long)frequency * usable <= range)
            {
                // A step of at most one pixel covers every position, even
                // when there are 2^32 logical ticks.
                for (int i = first; i <= last; i++)
                    yield return start + (horizontal ? i : usable - i);
                yield break;
            }

            // Regular ticks are more than a pixel apart. Start at the tick
            // just before the clip to include any that round into view.
            long firstTick = first * range / usable / frequency;
            for (long offset = firstTick * frequency; offset < range; offset += frequency)
            {
                int pixel = (int)Scale(horizontal ? offset : range - offset, usable, range);
                int distance = horizontal ? pixel : usable - pixel;
                if (distance > last || distance == usable)
                    break;
                if (distance >= first)
                    yield return start + pixel;
            }

            // A partial final interval can round onto this same pixel.
            if (last == usable)
                yield return start + (horizontal ? usable : 0);
        }
    }
}
