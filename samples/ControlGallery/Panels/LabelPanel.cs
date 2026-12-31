using System;
using System.Collections.Generic;
using System.Text;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Threading;
using SkiaSharp;
using MfnDrawing = ModernFormsNext.Drawing;

namespace ControlGallery.Panels
{
    public class LabelPanel : Panel
    {
        public LabelPanel ()
        {
            // 9 alignment labels
            var image1 = ImageLoader.Get ("button.png");
            var alignment_labels = CreateAlignmentLabels ();

            Controls.AddRange (alignment_labels.ToArray ());

            // Alignment label options
            var show_text_cb = Controls.Add (new CheckBox { Text = "Show Text", Top = 10, Left = 470, Checked = true });

            show_text_cb.CheckedChanged += (o, e) => {
                alignment_labels.ForEach (label => label.Text = show_text_cb.Checked ? label.TextAlign.ToString () : string.Empty);
            };

            var show_image_cb = Controls.Add (new CheckBox { Text = "Show Image", Top = 40, Left = 470 });

            show_image_cb.CheckedChanged += (o, e) => {
                alignment_labels.ForEach (label => label.Image = show_image_cb.Checked ? image1 : null);
            };

            var text_image_relation = Controls.Add (new ComboBox { Top = 70, Left = 470, Width = 150 });

            text_image_relation.Items.AddRange (Enum.GetNames<TextImageRelation> ());
            text_image_relation.SelectedIndex = 0;

            text_image_relation.SelectedIndexChanged += (o, e) => {
                var relation = Enum.Parse<TextImageRelation> (text_image_relation.SelectedItem?.ToString ()!);
                alignment_labels.ForEach (label => label.TextImageRelation = relation);
            };

            var ellipsisExamples = Controls.Add (new Button { Text = "Open ellipsis examples", Left = 470, Top = 110, Width = 210 });
            ellipsisExamples.Click += (_, _) => ShowEllipsisExamples (image1);

            // Other examples
            var lbl10 = new Label {
                Text = "Border",
                Left = 10,
                Top = 150,
                Height = 35,
                Width = 150,
                TextAlign = ContentAlignment.TopLeft
            };

            lbl10.Style.Border.Width = 1;
            lbl10.Style.Border.Top.Width = 5;
            lbl10.Style.Border.Left.Width = 5;

            Controls.Add (lbl10);

            Controls.Add (new Label { Text = "This text is too long to fit", Left = 10, Top = 190, Height = 35 });
            Controls.Add (new Label { Text = "This text is too long to fit", Left = 10, Top = 230, Height = 35, AutoEllipsis = true });
            Controls.Add (new Label { Text = "Disabled", Left = 10, Top = 270, Height = 35, Enabled = false });

            Controls.Add (new Label { Text = "This text is too long to fit on two lines", Left = 160, Top = 190, Height = 45, Multiline = true });
            Controls.Add (new Label { Text = "This text is too long to fit on two lines", Left = 160, Top = 250, Height = 45, Multiline = true, AutoEllipsis = true });
            Controls.Add(new Label { Text = "Line 1\nLine 2\nLine 3", Left = 310, Top = 190, Height = 60, Width = 100, Multiline = true });

            var textGradient = new MfnDrawing.LinearGradientBrush {
                StartPoint = new SKPoint (0, 0),
                EndPoint = new SKPoint (1, 0)
            };

            textGradient.GradientStops.Add (new MfnDrawing.GradientStop (Theme.AccentColor, 0f));
            textGradient.GradientStops.Add (new MfnDrawing.GradientStop (new SKColor (216, 59, 1), 0.55f));
            textGradient.GradientStops.Add (new MfnDrawing.GradientStop (Theme.AccentColor2, 1f));

            Controls.Add (new Label {
                Text = "Gradient text",
                Left = 310,
                Top = 270,
                Height = 35,
                Width = 150,
                TextAlign = ContentAlignment.MiddleLeft,
                TextBrush = textGradient
            });

            var backgroundGradient = new MfnDrawing.LinearGradientBrush {
                StartPoint = new SKPoint (0, 0),
                EndPoint = new SKPoint (1, 1)
            };

            backgroundGradient.GradientStops.Add (new MfnDrawing.GradientStop (new SKColor (255, 255, 255), 0f));
            backgroundGradient.GradientStops.Add (new MfnDrawing.GradientStop (new SKColor (225, 242, 255), 0.55f));
            backgroundGradient.GradientStops.Add (new MfnDrawing.GradientStop (new SKColor (255, 235, 214), 1f));

            var gradientBackgroundLabel = new Label {
                Text = "Gradient background",
                Left = 160,
                Top = 310,
                Height = 35,
                Width = 190,
                Padding = new Padding (6),
                TextAlign = ContentAlignment.MiddleLeft,
                BackgroundBrush = backgroundGradient
            };

            gradientBackgroundLabel.Style.Border.Width = 1;
            gradientBackgroundLabel.Style.Border.Color = Theme.BorderLowColor;

            Controls.Add (gradientBackgroundLabel);

            // Export only this fixed synthetic label, on an explicit user gesture.
            var export = Controls.Add(new Button { Bounds = new(470, 170, 220, 36), Text = "Export PNG in memory" });
            var status = Controls.Add(new Label { Bounds = new(470, 215, 280, 32), Text = "Local preview only" });
            var preview = Controls.Add(new Label { Bounds = new(470, 255, 210, 55), AutoSize = false });
            bool retired = false;
            preview.Disposed += (_, _) => { retired = true; preview.Image?.Dispose(); };
            export.Click += (_, _) =>
            {
                export.Enabled = false;
                var previous = preview.Image;
                preview.Image = null;
                previous?.Dispose();
                // Finish the button's own input invalidations before opening the capture.
                Dispatcher.UIThread.Post(async () =>
                {
                    if (retired || export.Parent == null) return;
                    try
                    {
                        using var result = await ControlCapture.CaptureAsync(gradientBackgroundLabel,
                            new CaptureOptions { MaximumPixels = 32_768, MaximumBytes = 131_072 });
                        await Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            if (retired || Parent == null) return;
                            if (result.Status == CaptureStatus.Success)
                                preview.Image = SKBitmap.Decode(result.Png.ToArray());
                            status.Text = result.Status == CaptureStatus.Success
                                ? $"Local PNG ({result.Png.Length} bytes)" : $"No export ({result.Status})";
                        });
                    }
                    catch (InvalidOperationException)
                    {
                        Dispatcher.UIThread.Post(() => { if (!retired) status.Text = "Export unavailable"; });
                    }
                    finally
                    {
                        Dispatcher.UIThread.Post(() => { if (!retired) export.Enabled = true; });
                    }
                });
            };

            Controls.Add (new Label { Text = "Image", Image = image1, Left = 10, Top = 310, Height = 35, ImageAlign = ContentAlignment.MiddleLeft, TextAlign = ContentAlignment.MiddleCenter });
            Controls.Add (new Label { Text = "Image", Image = image1, Left = 10, Top = 350, Height = 35, Enabled = false });
        }

        private static void ShowEllipsisExamples (SKBitmap image)
        {
            // A separate gallery window preserves the original 1506 x 48 dashboard recipe and
            // permits real monitor moves independently of the application's text-size selector.
            var form = new Form { Text = "Label ellipsis examples", Size = new System.Drawing.Size (1700, 760) };
            var examples = form.Controls.Add (new Panel { Dock = DockStyle.Fill, AutoScroll = true });
            var textSize = examples.Controls.Add (new Button { Text = "Label text: 100%", Left = 24, Top = 12, Width = 190 });
            var alignment = examples.Controls.Add (new Button { Text = "Align: Left", Left = 230, Top = 12, Width = 190 });
            examples.Controls.Add (new Label { Text = "Rows: ellipsis on / off / long fitting caption / real overflow / image. Move this window between monitors.", Left = 440, Top = 12, Width = 1100 });
            var labels = new List<Label>();
            string[] captions = ["Integration Sample", "Integration Sample",
                "Integration Sample: a long caption with enough space", "This long caption must overflow the narrow field",
                "An image leaves less space for this caption"];
            for (int i = 0; i < captions.Length; i++) {
                labels.Add (examples.Controls.Add (new Label {
                    Left = 24, Top = 60 + i * 120, Width = i < 3 ? 1506 : 420, Height = 48,
                    Text = captions[i], AutoEllipsis = i != 1, Font = new Font ("Segoe UI", 27, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleLeft, Image = i == 4 ? image : null,
                    ImageAlign = ContentAlignment.MiddleLeft, TextImageRelation = TextImageRelation.ImageBeforeText
                }));
            }
            int scaleIndex = 0;
            double[] scales = [1, 1.5, 2];
            textSize.Click += (_, _) => {
                scaleIndex = (scaleIndex + 1) % scales.Length;
                foreach (var label in labels) {
                    label.Font = new Font ("Segoe UI", (float)(27 * scales[scaleIndex]), FontStyle.Bold);
                    label.Height = (int)(48 * scales[scaleIndex]);
                }
                textSize.Text = $"Label text: {scales[scaleIndex]:P0}";
            };
            int alignmentIndex = 0;
            ContentAlignment[] alignments = [ContentAlignment.MiddleLeft, ContentAlignment.MiddleCenter, ContentAlignment.MiddleRight];
            string[] names = ["Left", "Center", "Right"];
            alignment.Click += (_, _) => {
                alignmentIndex = (alignmentIndex + 1) % alignments.Length;
                labels.ForEach (label => label.TextAlign = alignments[alignmentIndex]);
                alignment.Text = $"Align: {names[alignmentIndex]}";
            };
            form.Closed += (_, _) => form.Dispose ();
            form.Show ();
        }

        private List<Label> CreateAlignmentLabels ()
        {
            var labels = new List<Label> {
                CreateAlignmentLabel (ContentAlignment.TopLeft),
                CreateAlignmentLabel (ContentAlignment.TopCenter),
                CreateAlignmentLabel (ContentAlignment.TopRight),
                CreateAlignmentLabel (ContentAlignment.MiddleLeft),
                CreateAlignmentLabel (ContentAlignment.MiddleCenter),
                CreateAlignmentLabel (ContentAlignment.MiddleRight),
                CreateAlignmentLabel (ContentAlignment.BottomLeft),
                CreateAlignmentLabel (ContentAlignment.BottomCenter),
                CreateAlignmentLabel (ContentAlignment.BottomRight)
            };

            return labels;
        }

        private Label CreateAlignmentLabel (ContentAlignment alignment)
        {
            var label = new Label {
                Text = alignment.ToString (),
                Left = GetAlignmentLeft (alignment),
                Top = GetAlignmentTop (alignment),
                Height = 35,
                Width = 150,
                TextAlign = alignment,
                ImageAlign = alignment,
                Padding = new Padding (3)
            };

            label.Style.Border.Width = 1;

            return label;
        }

        private static int GetAlignmentLeft (ContentAlignment alignment)
        {
            return alignment switch {
                ContentAlignment.TopLeft => 10,
                ContentAlignment.MiddleLeft => 10,
                ContentAlignment.BottomLeft => 10,
                ContentAlignment.TopCenter => 160,
                ContentAlignment.MiddleCenter => 160,
                ContentAlignment.BottomCenter => 160,
                ContentAlignment.TopRight => 310,
                ContentAlignment.MiddleRight => 310,
                ContentAlignment.BottomRight => 310,
                _ => throw new NotImplementedException ()
            };
        }

        private static int GetAlignmentTop (ContentAlignment alignment)
        {
            return alignment switch {
                ContentAlignment.TopLeft => 10,
                ContentAlignment.TopCenter => 10,
                ContentAlignment.TopRight => 10,
                ContentAlignment.MiddleLeft => 45,
                ContentAlignment.MiddleCenter => 45,
                ContentAlignment.MiddleRight => 45,
                ContentAlignment.BottomLeft => 80,
                ContentAlignment.BottomCenter => 80,
                ContentAlignment.BottomRight => 80,
                _ => throw new NotImplementedException ()
            };
        }
    }
}
