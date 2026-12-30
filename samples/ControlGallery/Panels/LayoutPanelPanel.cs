using System;
using System.Drawing;
using ModernFormsNext;
using ModernFormsNext.Layout;

namespace ControlGallery.Panels;

/// <summary>Switches one set of keyboard-accessible buttons between two arrangements.</summary>
public sealed class LayoutPanelPanel : Panel
{
    /// <summary>Creates a live example using only public framework APIs.</summary>
    public LayoutPanelPanel ()
    {
        var tiles = Controls.Add (new LayoutPanel {
            Name = "Tiles", Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding (12), Spacing = 8, TabIndex = 2
        });
        var toolbar = Controls.Add (new Panel { Dock = DockStyle.Top, Height = 64, TabIndex = 0 });
        var toggle = toolbar.Controls.Add (new Button {
            Text = "Switch layout", AccessibleAutomationId = "layout.switch", Bounds = new (12, 8, 170, 48), TabIndex = 0
        });
        var gap = toolbar.Controls.Add (new Button {
            Text = "Spacing: 8", AccessibleAutomationId = "layout.spacing", Bounds = new (190, 8, 150, 48), TabIndex = 1
        });
        var featured = new FeaturedTiles ();
        toggle.Click += (_, _) => tiles.Strategy = tiles.Strategy == null ? featured : null;
        gap.Click += (_, _) => {
            tiles.Spacing = tiles.Spacing == 8 ? 16 : 8;
            gap.Text = $"Spacing: {tiles.Spacing}";
        };

        string[] names = { "Featured", "Travel", "Design", "Music", "Books" };
        for (int i = 0; i < names.Length; i++) {
            var tile = tiles.Controls.Add (new Button {
                Text = names[i], AccessibleAutomationId = $"layout.tile.{i}", TabIndex = i,
                Tag = i == 0, Size = new Size (160, 56)
            });
            tile.Click += (_, _) => tile.Text = tile.Text.EndsWith (" ✓", StringComparison.Ordinal)
                ? tile.Text[..^2] : tile.Text + " ✓";
        }
    }

    // A consumer-defined strategy. The lead item spans both columns and other rows
    // follow collection order. Content wider than the viewport remains scrollable.
    private sealed class FeaturedTiles : PanelLayoutStrategy
    {
        public override Size Measure (PanelLayoutContext context, Size availableSize)
            => Place (context, availableSize.Width, false);

        public override void Arrange (PanelLayoutContext context, Size finalSize)
            => Place (context, finalSize.Width, true);

        private static Size Place (PanelLayoutContext context, int width, bool arrange)
        {
            if (context.Count == 0)
                return Size.Empty;
            int gap = context.Spacing;
            int height = 56;
            int minimum = 130;
            for (int i = 0; i < context.Count; i++) {
                var preferred = context.Measure (context[i], Size.Empty);
                minimum = Math.Max (minimum, preferred.Width);
                height = Math.Max (height, preferred.Height);
            }
            checked {
                width = Math.Max (width, 2 * minimum + gap);
                int column = (width - gap) / 2;
                int bottom = 0;
                bool second = false;
                for (int i = 0; i < context.Count; i++) {
                    var child = context[i];
                    bool lead = child.Tag is true;
                    int top = second && !lead ? bottom - height : i == 0 ? 0 : bottom + gap;
                    int left = second && !lead ? column + gap : 0;
                    bottom = top + (lead ? height * 2 : height);
                    if (arrange)
                        context.Arrange (child, new Rectangle (left, top, lead || second ? width - left : column, bottom - top));
                    second = !lead && !second;
                }
                return new Size (width, bottom);
            }
        }
    }
}
