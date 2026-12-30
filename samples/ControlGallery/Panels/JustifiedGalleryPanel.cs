using System;
using System.Linq;
using ModernFormsNext;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Demonstrates mixed archive formats using synthetic artwork and no external files.</summary>
public sealed class JustifiedGalleryPanel : Panel
{
    private static readonly double[] Formats = [0.5, 2, 1, 1, 0.5, 1.5, 0.75, 1.25];

    /// <summary>Creates a virtualized archive. Resize it, select a print and navigate by visual row.</summary>
    public JustifiedGalleryPanel()
    {
        var gallery = Controls.Add(new CollectionView
        {
            Dock = DockStyle.Fill, AccessibleName = "Archive prints", ItemsLayout = ItemsLayout.Justified,
            JustifiedOptions = new(i => Formats[i % Formats.Length], spacing: 5)
        });
        gallery.DataTemplate = DataTemplate.Create<int, Print>(
            () => new Print(gallery),
            (print, index) =>
            {
                print.Index = index;
                print.AccessibleName = $"Print {index + 1}";
                print.Invalidate();
            },
            (print, _) => print.AccessibleName = null);
        gallery.ItemsSource = Enumerable.Range(0, 10_000).ToArray();
    }

    private sealed class Print(CollectionView owner) : Panel
    {
        internal int Index { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float w = ClientRectangle.Width, h = ClientRectangle.Height;
            using var paint = new SKPaint { IsAntialias = true };
            paint.Color = Index % 2 == 0 ? new SKColor(32, 85, 113) : new SKColor(193, 87, 62);
            e.Canvas.DrawRect(0, 0, w, h, paint);
            paint.Color = new SKColor(255, 220, 140);
            e.Canvas.DrawCircle(w * 0.67f, h * 0.35f, Math.Min(w, h) * 0.19f, paint);
            paint.Color = new SKColor(20, 48, 65);
            using var ridge = new SKPathBuilder();
            ridge.MoveTo(0, h * 0.68f);
            ridge.LineTo(w * 0.33f, h * (0.32f + Index % 5 * 0.07f));
            ridge.LineTo(w, h * 0.8f);
            ridge.LineTo(w, h);
            ridge.LineTo(0, h);
            ridge.Close();
            using var silhouette = ridge.Detach();
            e.Canvas.DrawPath(silhouette, paint);
            if (owner.SelectedIndex == Index)
            {
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = e.LogicalToDeviceUnits(4);
                paint.Color = SKColors.Gold;
                e.Canvas.DrawRect(0, 0, w, h, paint);
            }
            if (Focused && ShowFocusCues) e.Canvas.DrawFocusRectangle(ClientRectangle, 1);
        }
    }
}
