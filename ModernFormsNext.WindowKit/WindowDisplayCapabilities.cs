namespace ModernFormsNext.WindowKit.Platform;

/// <summary>Contains detached facts about the display associated with a window.</summary>
/// <remarks>
/// Read another snapshot after the window moves or the display configuration changes.
/// The dimensions describe the bounds reported by the backend and do not identify the display hardware.
/// </remarks>
public readonly record struct WindowDisplayCapabilities
{
    private WindowDisplayCapabilities(PixelSize? pixelSize, double? scaling)
        => (PixelSize, Scaling) = (pixelSize, scaling);

    /// <summary>Gets the backend-reported display width and height in pixels, or null when unavailable.</summary>
    public PixelSize? PixelSize { get; }

    /// <summary>Gets the effective pixels per logical pixel on the display, or null when unavailable.</summary>
    public double? Scaling { get; }

    /// <summary>Gets the orientation indicated by the reported bounds, or Unknown for square or unavailable bounds.</summary>
    public DisplayOrientation Orientation => PixelSize switch
    {
        { Width: var width, Height: var height } when width < height => DisplayOrientation.Portrait,
        { Width: var width, Height: var height } when width > height => DisplayOrientation.Landscape,
        _ => DisplayOrientation.Unknown
    };

    internal static WindowDisplayCapabilities FromScreen(Screen? screen)
    {
        if (screen is null)
            return default;

        var size = screen.Bounds.Size;
        double scale = screen.Scaling;
        return new(size.Width > 0 && size.Height > 0 ? size : null,
            double.IsFinite(scale) && scale > 0 ? scale : null);
    }
}

/// <summary>Describes the aspect orientation of reported display bounds.</summary>
public enum DisplayOrientation
{
    /// <summary>The bounds cannot establish an orientation.</summary>
    Unknown,

    /// <summary>The reported bounds are taller than they are wide.</summary>
    Portrait,

    /// <summary>The reported bounds are wider than they are tall.</summary>
    Landscape
}
