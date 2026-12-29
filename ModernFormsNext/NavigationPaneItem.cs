using System;
using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>
/// Represents one choice in a <see cref="NavigationPane"/>.
/// </summary>
/// <remarks>Update attached items on the UI thread. The application owns the bitmap and tag.</remarks>
public class NavigationPaneItem : ILayoutable
{
    private bool enabled = true;
    private Padding margin = new Padding (4);
    private string text;
    private SKBitmap? image;

    /// <summary>
    /// Initializes a new instance of the NavigationPaneItem class.
    /// </summary>
    /// <param name="image">The caller-owned image to display.</param>
    /// <param name="text">Optional label. A null label becomes an empty string.</param>
    public NavigationPaneItem (SKBitmap image, string? text = null)
    {
        this.image = image;
        this.text = text ?? string.Empty;
    }

    /// <summary>
    /// Gets the current bounding box of the item.
    /// </summary>
    /// <value>The last layout rectangle in pane-local device pixels, initially empty.</value>
    public Rectangle Bounds { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether the item is enabled.
    /// </summary>
    /// <value>True when attached to an enabled pane and locally enabled (the local default).</value>
    /// <remarks>Disabled items ignore clicks but remain eligible for programmatic selection and removal fallback.</remarks>
    public bool Enabled {
        get => enabled && Parent?.Enabled == true;
        set {
            if (enabled != value) {
                enabled = value;
                Parent?.Invalidate ();
            }
        }
    }

    /// <summary>
    /// Gets the preferred size of the item.
    /// </summary>
    /// <param name="proposedSize">Available size, ignored for this fixed-size choice.</param>
    /// <returns>A square of 40 logical pixels scaled by the parent, or 40 pixels per side when detached.</returns>
    public Size GetPreferredSize (Size proposedSize)
    {
        var size = Parent?.LogicalToDeviceUnits (40) ?? 40;

        return new Size (size, size);
    }

    /// <summary>
    /// Gets a value indicating if the item currently has the mouse hovered over it.
    /// </summary>
    /// <value>True for the last pointer target while attached. Removing or replacing it clears hover.</value>
    public bool Hovered => Parent?.Items is { HoveredIndex: >= 0 } items && items[items.HoveredIndex] == this;

    /// <summary>
    /// Gets or sets the image displayed on the item.
    /// </summary>
    /// <value>The supplied bitmap, or null for no icon. Replacing it does not dispose the old bitmap.</value>
    public SKBitmap? Image {
        get => image;
        set {
            if (image != value) {
                image = value;
                Parent?.Invalidate ();
            }
        }
    }

    /// <summary>
    /// Gets or sets the amount of space to leave between this item and other elements.
    /// </summary>
    /// <value>Four pixels on each side by default, applied on the next layout.</value>
    public Padding Margin {
        get => margin;
        set {
            if (margin != value) {
                margin = value;
                Parent?.ItemsChanged (selectionChanged: false);
            }
        }
    }

    /// <summary>
    /// Gets or sets the amount of space to leave between the text and the border of the item.
    /// </summary>
    /// <value>Defaults to 14 on the left and right and zero vertically. The stock renderer centers content in the full bounds.</value>
    public Padding Padding { get; set; } = new Padding (14, 0, 14, 0);

    /// <summary>
    /// Gets the NavigationPane this item is currently a part of.
    /// </summary>
    /// <value>The owning pane, or null before attachment and after removal, replacement or clearing.</value>
    public NavigationPane? Parent { get; internal set; }

    /// <summary>
    /// Gets a value indicating if the item is currently the selected item.
    /// </summary>
    /// <value>True only when this instance is its parent's selected item. False when detached.</value>
    public bool Selected => Parent?.SelectedItem == this;

    /// <summary>
    /// Sets the bounding box of the item. This is internal API and should not be called.
    /// </summary>
    /// <param name="x">Left edge in device pixels.</param>
    /// <param name="y">Top edge in device pixels.</param>
    /// <param name="width">Width in device pixels.</param>
    /// <param name="height">Height in device pixels.</param>
    /// <param name="specified">Layout flags. This implementation always applies all four values.</param>
    public void SetBounds (int x, int y, int width, int height, BoundsSpecified specified = BoundsSpecified.All)
    {
        Bounds = new Rectangle (x, y, width, height);
    }

    /// <summary>
    /// Gets or sets an object with additional user data about this item.
    /// </summary>
    /// <value>Application data, initially null.</value>
    public object? Tag { get; set; }

    /// <summary>
    /// Gets or sets the text displayed on the item.
    /// </summary>
    /// <value>The label provided at construction, empty by default. Changes request a repaint while attached.</value>
    public string Text {
        get => text;
        set {
            if (text != value) {
                text = value;
                Parent?.Invalidate ();
            }
        }
    }
}
