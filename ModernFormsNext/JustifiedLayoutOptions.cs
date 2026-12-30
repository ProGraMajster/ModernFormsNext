namespace ModernFormsNext;

/// <summary>Immutable row policy for <see cref="ItemsLayout.Justified"/> in logical pixels.</summary>
/// <remarks>The host borrows the callback. Supply cached metadata only, without loading source items or images.
/// A partial final row is left aligned and never enlarged beyond the target height.</remarks>
public sealed class JustifiedLayoutOptions
{
    /// <summary>Creates a bounded gallery row policy.</summary>
    /// <param name="aspectRatio">UI-thread lookup by occurrence index. Null means square previews.</param>
    /// <param name="targetHeight">Preferred row height, default 120.</param>
    /// <param name="minimumHeight">Smallest preferred row height, default 80.</param>
    /// <param name="maximumHeight">Largest row height, default 180.</param>
    /// <param name="spacing">Nonnegative gap between adjacent previews and rows, default 4.</param>
    /// <exception cref="ArgumentOutOfRangeException">Heights are not positive and ordered or spacing is negative.</exception>
    public JustifiedLayoutOptions(Func<int, double?>? aspectRatio = null, int targetHeight = 120,
        int minimumHeight = 80, int maximumHeight = 180, int spacing = 4)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumHeight);
        ArgumentOutOfRangeException.ThrowIfLessThan(targetHeight, minimumHeight);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumHeight, targetHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(spacing);
        AspectRatio = aspectRatio;
        TargetHeight = targetHeight;
        MinimumHeight = minimumHeight;
        MaximumHeight = maximumHeight;
        Spacing = spacing;
    }

    /// <summary>Gets the optional width/height provider. Missing, nonfinite or out-of-range values outside [1/8, 8] use 1.</summary>
    public Func<int, double?>? AspectRatio { get; }
    /// <summary>Gets the preferred height in logical pixels.</summary>
    public int TargetHeight { get; }
    /// <summary>Gets the minimum height, relaxed when even one preview cannot fit the viewport.</summary>
    public int MinimumHeight { get; }
    /// <summary>Gets the maximum height. Rows that cannot fill the width at this height leave trailing space.</summary>
    public int MaximumHeight { get; }
    /// <summary>Gets the gap in logical pixels, excluding outer padding.</summary>
    public int Spacing { get; }
}
