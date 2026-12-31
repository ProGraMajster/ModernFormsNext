using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Animations;

/// <summary>Selects the geometry of a confetti burst.</summary>
public enum ConfettiShape
{
    /// <summary>Draw alternating disks and strips.</summary>
    Mixed,
    /// <summary>Draw disks with a three-unit radius.</summary>
    Circle,
    /// <summary>Draw horizontal eight-by-four logical unit strips.</summary>
    Strip
}

/// <summary>Describes one repeatable, host-local burst and optional floating cue.</summary>
/// <remarks>
/// Values are immutable after initialization. Coordinates are logical units, positive down and right.
/// Validation occurs before replacement in <see cref="FeedbackEffect.Play"/>. The optional bitmap is borrowed.
/// </remarks>
public sealed class FeedbackOptions
{
    private IReadOnlyList<Color> palette = Array.AsReadOnly<Color>(
        [Color.DeepSkyBlue, Color.Gold, Color.MediumSeaGreen, Color.HotPink]);

    /// <summary>Gets the host-local launch point, or null for the current center. Each coordinate is within ±32768.</summary>
    public PointF? Origin { get; init; }

    /// <summary>Gets the clockwise angle from right in degrees, −360 to 360. Default −90 points up.</summary>
    public float Direction { get; init; } = -90;

    /// <summary>Gets the full angular width in degrees, 0 to 360. Defaults to 100.</summary>
    public float Spread { get; init; } = 100;

    /// <summary>Gets launch speed in logical units per second, 0 to 4096. Defaults to 140.</summary>
    public float Velocity { get; init; } = 140;

    /// <summary>Gets downward acceleration in logical units per second squared, ±4096. Defaults to 320.</summary>
    public float Gravity { get; init; } = 320;

    /// <summary>Gets the unscaled duration, 1 ms through 5 seconds. Defaults to one second.</summary>
    public TimeSpan Lifetime { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Gets the particle count, 0 to 128. Defaults to 32. Zero requires a cue.</summary>
    public int Count { get; init; } = 32;

    /// <summary>Gets the deterministic launch seed. All integers are valid. Defaults to 1.</summary>
    public int Seed { get; init; } = 1;

    /// <summary>Gets the particle geometry. Defaults to <see cref="ConfettiShape.Mixed"/>.</summary>
    public ConfettiShape Shape { get; init; }

    /// <summary>Gets a snapshot of 1 to 16 colors cycled in launch order. Defaults to blue, gold, green and pink.</summary>
    /// <exception cref="ArgumentNullException">The supplied list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The list has fewer than one or more than 16 entries.</exception>
    public IReadOnlyList<Color> Palette
    {
        get => palette;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            int length = value.Count;
            if (length is < 1 or > 16)
                throw new ArgumentOutOfRangeException(nameof(value));
            var copy = new Color[length];
            for (int i = 0; i < length; i++)
                copy[i] = value[i];
            palette = Array.AsReadOnly(copy);
        }
    }

    /// <summary>Gets optional single-line cue text up to 64 UTF-16 units. Null or empty omits text.</summary>
    /// <remarks>Uses simple Skia glyph drawing without shaping, font fallback or bidirectional layout.
    /// Present localized, complex and accessible content in a separate label.</remarks>
    public string? Text { get; init; }

    /// <summary>Gets an optional caller-owned icon. Keep it valid and unchanged until cancellation or completion.</summary>
    public SKBitmap? Icon { get; init; }

    /// <summary>Gets the cue displacement, within ±4096 per axis. Defaults to 32 logical units up.</summary>
    public PointF Offset { get; init; } = new(0, -32);

    /// <summary>Gets whether to use cubic ease-out for cue travel. False uses linear travel. Defaults to true.</summary>
    public bool EaseOut { get; init; } = true;

    /// <summary>Gets whether the cue fades linearly to transparent. Defaults to true.</summary>
    public bool Fade { get; init; } = true;

    internal void Validate()
    {
        static void Range(float value, float min, float max, string name)
        {
            if (!float.IsFinite(value) || value < min || value > max)
                throw new ArgumentOutOfRangeException(name);
        }

        if (Origin is { } origin)
        {
            Range(origin.X, -32768, 32768, nameof(Origin));
            Range(origin.Y, -32768, 32768, nameof(Origin));
        }
        Range(Direction, -360, 360, nameof(Direction));
        Range(Spread, 0, 360, nameof(Spread));
        Range(Velocity, 0, 4096, nameof(Velocity));
        Range(Gravity, -4096, 4096, nameof(Gravity));
        Range(Offset.X, -4096, 4096, nameof(Offset));
        Range(Offset.Y, -4096, 4096, nameof(Offset));
        if (Lifetime < TimeSpan.FromMilliseconds(1) || Lifetime > TimeSpan.FromSeconds(5))
            throw new ArgumentOutOfRangeException(nameof(Lifetime));
        if (Count is < 0 or > 128 || (Count == 0 && string.IsNullOrEmpty(Text) && Icon is null))
            throw new ArgumentOutOfRangeException(nameof(Count));
        if (!Enum.IsDefined(Shape))
            throw new ArgumentOutOfRangeException(nameof(Shape));
        if (Text is { Length: > 64 } || Text?.Any(char.IsControl) == true)
            throw new ArgumentOutOfRangeException(nameof(Text));
        if (Icon is { } icon)
            ObjectDisposedException.ThrowIf(icon.Handle == IntPtr.Zero, icon);
    }
}
