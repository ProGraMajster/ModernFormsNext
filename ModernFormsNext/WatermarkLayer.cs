using System.Drawing;
using Brush = ModernFormsNext.Drawing.Brush;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Describes a local visual annotation for <see cref="Control.Watermark"/>.</summary>
/// <remarks>
/// Configure on the UI thread. Use a <c>with</c> expression to replace this value. Each target
/// owns its raster cache, never the supplied image, brush or delegate. This decoration does
/// not prevent capture. Text is decorative and contributes no accessible name.
/// Hosted native surfaces are excluded even when their host is a descendant of the target.
/// See <see cref="Control.Watermark"/> for the native airspace limitation.
/// </remarks>
/// <example><code>
/// panel.Watermark = new WatermarkLayer { Text = "DRAFT", Opacity = .2f };
/// </code></example>
public sealed record WatermarkLayer
{
    /// <summary>Creates a repeated, translucent DRAFT annotation.</summary>
    public WatermarkLayer() { }

    /// <summary>Gets the centered primary line, initially DRAFT. Null or empty hides it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">More than 1024 UTF-16 units.</exception>
    public string? Text { get; init => field = Line(value); } = "DRAFT";

    /// <summary>Gets the optional smaller second line. Null (default) or empty hides it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">More than 1024 UTF-16 units.</exception>
    public string? SecondaryText { get; init => field = Line(value); }

    /// <summary>Gets a borrowed image stretched behind the vector and text. Defaults to null.</summary>
    /// <remarks>Keep the image alive until replaced or detached on every target.</remarks>
    public SKImage? Image { get; init; }

    /// <summary>Gets an optional painter called on a cache miss with a borrowed, rotated logical tile canvas and bounds.</summary>
    /// <remarks>Do not retain or dispose the canvas, change the tree or reenter painting.
    /// Exceptions propagate. Call <see cref="Control.InvalidateWatermark"/> after changing painter state.</remarks>
    public Action<SKCanvas, SKRect>? Painter { get; init; }

    /// <summary>Gets the shared text brush. Null uses the current style foreground. Changes repaint automatically.</summary>
    public Brush? TextBrush { get; init; }

    /// <summary>Gets the logical primary font size before theme text scaling. Defaults to 24.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside 1 through 256 or nonfinite.</exception>
    public float FontSize { get; init => field = Range(value, 1, 256); } = 24;

    /// <summary>Gets the logical tile dimensions, initially 160 by 88.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Either dimension outside 1 through 4096 or nonfinite.</exception>
    public SizeF TileSize { get; init => field = Dimensions(value, 1); } = new(160, 88);

    /// <summary>Gets the logical space after each repeated tile, initially 32 by 24.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Either dimension outside 0 through 4096 or nonfinite.</exception>
    public SizeF Gap { get; init => field = Dimensions(value, 0); } = new(32, 24);

    /// <summary>Gets the logical offset from the aligned origin. Positive offsets move right and down. Defaults to zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Either coordinate nonfinite or greater than 1,000,000 in magnitude.</exception>
    public PointF Phase
    {
        get;
        init => field = new(Range(value.X, -1_000_000, 1_000_000), Range(value.Y, -1_000_000, 1_000_000));
    }

    /// <summary>Gets the anchor tile alignment in the padded viewport. Defaults to top left.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Undefined alignment.</exception>
    public ContentAlignment Alignment
    {
        get;
        init => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = ContentAlignment.TopLeft;

    /// <summary>Gets clockwise degrees about the tile center, initially -25. Rotation clips inside the tile.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Nonfinite or outside -360 through 360.</exception>
    public float Rotation { get; init => field = Range(value, -360, 360); } = -25;

    /// <summary>Gets the alpha multiplier of the complete tile, initially 0.16. Zero hides the annotation.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Nonfinite or outside 0 through 1.</exception>
    public float Opacity { get; init => field = Range(value, 0, 1); } = .16f;

    /// <summary>Gets whether the tile repeats in both directions (default) or appears once.</summary>
    public bool Repeat { get; init; } = true;

    /// <summary>Gets whether to subtract the target <see cref="ScrollableControl"/>'s logical scroll offset.
    /// Defaults to false for viewport placement. Ancestor movement always moves the entire target.</summary>
    public bool ScrollWithContent { get; init; }

    private static string? Line(string? value) => value?.Length > 1024 ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    private static SizeF Dimensions(SizeF size, float min) => new(Range(size.Width, min, 4096), Range(size.Height, min, 4096));
    private static float Range(float value, float min, float max) =>
        value >= min && value <= max ? value : throw new ArgumentOutOfRangeException(nameof(value));
}
