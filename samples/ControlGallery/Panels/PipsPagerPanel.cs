using System;
using System.Linq;
using ModernFormsNext;
using ModernFormsNext.Virtualization;
using SkiaSharp;

namespace ControlGallery.Panels;

/// <summary>Shows five synthetic landscape photos and a ten-thousand-page virtual album.</summary>
public sealed class PipsPagerPanel : BasePanel
{
    private static readonly string[] Photos = { "Golden hour", "Blue ridge", "Rose dawn", "Green valley", "Twilight" };

    /// <summary>Creates a swipeable album with shared page selection, arrow controls and a live counter.</summary>
    public PipsPagerPanel()
    {
        var tools = Controls.Add(new Panel { Dock = DockStyle.Top, Height = 56 });
        var album = tools.Controls.Add(new Button { Bounds = new(4, 4, 126, 44), Text = "5 photos" });
        var many = tools.Controls.Add(new Button { Bounds = new(136, 4, 140, 44), Text = "10,000 pages" });
        var jump = tools.Controls.Add(new Button { Bounds = new(282, 4, 116, 44), Text = "Last page" });
        var rtl = tools.Controls.Add(new Button { Bounds = new(404, 4, 100, 44), Text = "RTL / LTR" });
        var label = Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 54, Multiline = true });
        var carousel = Controls.Add(new CarouselView { Dock = DockStyle.Fill, ShowNavigationButtons = true,
            ItemTemplate = new PhotoTemplate(), AccessibleName = "Landscape album" });
        var pager = Controls.Add(new PipsPager { Dock = DockStyle.Bottom, Height = 60, Carousel = carousel,
            MaxVisibleIndicators = 5, PreviousButton = PipButtonPolicy.Always, NextButton = PipButtonPolicy.Always,
            SelectedIndicatorShape = PipShape.Diamond, SelectedIndicatorSize = 20, AccessibleName = "Choose a landscape" });
        tools.BringToFront();
        label.BringToFront();
        pager.BringToFront();

        void ShowPage()
        {
            int index = pager.SelectedIndex;
            label.Text = index < 0 ? "No page selected" :
                $"{Photos[index % Photos.Length]}  ·  Page {index + 1:N0} of {pager.PageCount:N0}\nSwipe, tap a dot or focus the pager and use arrows, Home and End.";
        }

        pager.SelectedIndexChanged += (_, _) => ShowPage();
        album.Click += (_, _) => carousel.ItemsSource = Photos;
        many.Click += (_, _) =>
        {
            carousel.ItemsSource = Enumerable.Range(0, 10000).ToArray();
            carousel.SelectedIndex = 4999;
        };
        jump.Click += (_, _) => pager.SelectedIndex = pager.PageCount - 1;
        rtl.Click += (_, _) => carousel.RightToLeft = pager.RightToLeft =
            pager.RightToLeft == RightToLeft.Yes ? RightToLeft.No : RightToLeft.Yes;
        carousel.ItemsSource = Photos;
    }

    private sealed class PhotoTemplate : IItemContainerFactory<Control>
    {
        public Control CreateContainer() => new Landscape();
        public void PrepareContainer(Control container, int index)
        {
            ((Landscape)container).Scene = index % Photos.Length;
            container.AccessibleName = Photos[index % Photos.Length];
            container.Invalidate();
        }
        public void ClearContainer(Control container, int previousIndex) => container.AccessibleName = null;
        public void DiscardContainer(Control container) => container.Dispose();
    }

    private sealed class Landscape : Control
    {
        internal int Scene;
        private static readonly SKColor[] Sky = { new(244, 159, 84), new(80, 160, 207), new(237, 142, 150),
            new(117, 183, 157), new(111, 99, 169) };

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float w = ClientRectangle.Width, h = ClientRectangle.Height;
            using var paint = new SKPaint { IsAntialias = true, Color = Sky[Scene] };
            e.Canvas.DrawRect(0, 0, w, h, paint);
            paint.Color = new SKColor(255, 235, 188);
            e.Canvas.DrawCircle(w * (.22f + .14f * Scene), h * .32f, Math.Min(w, h) * .13f, paint);
            for (int layer = 0; layer < 4; layer++)
            {
                using var ridge = new SKPathBuilder();
                ridge.MoveTo(0, h);
                for (int i = 0; i <= 60; i++)
                {
                    float phase = i * .12f + Scene + layer * 2;
                    ridge.LineTo(w * i / 60, h * (.52f + layer * .11f + .08f * MathF.Sin(phase) + .025f * MathF.Sin(phase * 3)));
                }
                ridge.LineTo(w, h);
                ridge.Close();
                using var path = ridge.Detach();
                paint.Color = new SKColor(17, 43, 65, (byte)(90 + layer * 40));
                e.Canvas.DrawPath(path, paint);
            }
        }
    }
}
