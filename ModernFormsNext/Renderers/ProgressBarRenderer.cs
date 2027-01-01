using System;

namespace ModernFormsNext.Renderers
{
    /// <summary>
    /// Represents a class that can render a ProgressBar.
    /// </summary>
    public class ProgressBarRenderer : Renderer<ProgressBar>
    {
        /// <inheritdoc/>
        protected override void Render (ProgressBar control, PaintEventArgs e)
        {
            DrawFill(control, e, control.PaddedClientRectangle, control.Enabled, false);
        }

        internal static void DrawFill(ProgressBar control, PaintEventArgs e, System.Drawing.Rectangle client_area, bool enabled, bool rtl, SkiaSharp.SKColor? ink = null)
        {
            // Prevent divide by zero
            if (control.Maximum == control.Minimum)
                return;

            var percent = (float)(control.Value - control.Minimum) / (control.Maximum - control.Minimum);
            var filled_pixels = (int)(percent * client_area.Width);

            if (filled_pixels > 0)
                e.Canvas.FillRectangle (rtl ? client_area.Right - filled_pixels : client_area.X, client_area.Y, filled_pixels, client_area.Height, ink ?? (enabled ? Theme.AccentColor2 : Theme.ForegroundDisabledColor));
        }
    }
}
