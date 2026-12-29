using System.ComponentModel;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>
/// Represents a collection of images that can be used by controls.
/// </summary>
/// <remarks>Keep the list alive while controls use its images. Disposing the list releases its stored bitmaps.</remarks>
public class ImageList : Component
{
    private static readonly SKSize s_defaultImageSize = new (32, 32);

    /// <summary>
    /// Creates an empty list with a default image size of 32 by 32 pixels.
    /// </summary>
    public ImageList ()
    {
        Images = new (s_defaultImageSize);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageList"/> class and adds it to the specified container.
    /// </summary>
    /// <param name="container">The component container that owns the image list.</param>
    /// <exception cref="ArgumentNullException"><paramref name="container"/> is <see langword="null"/>.</exception>
    public ImageList (IContainer container) : this ()
    {
        ArgumentNullException.ThrowIfNull (container);

        container.Add (this);
    }

    /// <summary>Gets the ordered images shared by controls.</summary>
    /// <value>The same collection for the lifetime of the list, initially empty.</value>
    public ImageCollection Images { get; }

    /// <summary>Gets or sets the target size for copies added to <see cref="Images"/>.</summary>
    /// <value>The width and height in pixels, initially 32 by 32.</value>
    /// <exception cref="InvalidOperationException">The size changes while the collection contains images.</exception>
    public SKSize ImageSize {
        get => Images.ImageSize;
        set => Images.SetImageSize (value);
    }

    /// <summary>Releases the stored bitmaps when disposing the list.</summary>
    /// <param name="disposing">True to dispose managed resources.</param>
    protected override void Dispose (bool disposing)
    {
        if (disposing)
            Images.Dispose ();

        base.Dispose (disposing);
    }
}
