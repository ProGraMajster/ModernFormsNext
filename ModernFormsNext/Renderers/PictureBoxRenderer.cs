using System;
using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Renderers
{
    /// <summary>
    /// Draws a <see cref="PictureBox"/> image or its loading error indicator.
    /// </summary>
    public class PictureBoxRenderer : Renderer<PictureBox>
    {
        /// <summary>Draws the current frame using the selected size mode.</summary>
        /// <param name="control">The picture box to paint.</param>
        /// <param name="e">The current paint context with the control clip already applied.</param>
        protected override void Render (PictureBox control, PaintEventArgs e)
        {
            if (control.Image != null) {
                var client = control.PaddedClientRectangle;

                switch (control.SizeMode) {
                    //case PictureBoxSizeMode.AutoSize:
                    case PictureBoxSizeMode.Normal:
                        e.Canvas.DrawBitmap (control.Image, new Rectangle (0, 0, control.Image.Width, control.Image.Height), !control.Enabled);
                        break;
                    case PictureBoxSizeMode.StretchImage:
                        e.Canvas.DrawBitmap (control.Image, client, !control.Enabled);
                        break;
                    case PictureBoxSizeMode.CenterImage:
                        var origin = Center (client, new Size (control.Image.Width, control.Image.Height));
                        e.Canvas.DrawBitmap (control.Image, origin.X, origin.Y, !control.Enabled);
                        break;
                    case PictureBoxSizeMode.Zoom:
                        Size image_size;

                        if (((float)control.Image.Width / control.Image.Height) >= ((float)client.Width / client.Height))
                            image_size = new Size (client.Width, (control.Image.Height * client.Width) / control.Image.Width);
                        else
                            image_size = new Size ((control.Image.Width * client.Height) / control.Image.Height, client.Height);

                        e.Canvas.DrawBitmap (control.Image, new Rectangle (Center (client, image_size), image_size), !control.Enabled);
                        break;
                }
            } else if (control.IsErrored) {
                var client = control.PaddedClientRectangle;

                e.Canvas.DrawLine(client.Left, client.Top, client.Right, client.Bottom, Theme.WarningHighlightColor, control.LogicalToDeviceUnits(2));
                e.Canvas.DrawLine(client.Left, client.Bottom, client.Right, client.Top, Theme.WarningHighlightColor, control.LogicalToDeviceUnits(2));
            }
        }

        // Both inputs are in device pixels. Keep separate halves for the existing odd-size rounding.
        private static Point Center (Rectangle client, Size image)
            => new Point (client.Left + client.Width / 2 - image.Width / 2,
                          client.Top + client.Height / 2 - image.Height / 2);
    }
}
