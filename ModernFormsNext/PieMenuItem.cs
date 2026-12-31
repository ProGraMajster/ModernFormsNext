using System.ComponentModel;

namespace ModernFormsNext;

/// <summary>A menu command with a relative angular weight in a <see cref="PieMenu"/>.</summary>
/// <remarks>Configure on the UI thread. Images and commands are borrowed, as for <see cref="MenuItem"/>.</remarks>
public sealed class PieMenuItem : MenuItem
{
    private double weight = 1;

    /// <summary>Creates an empty, unit-weight command.</summary>
    public PieMenuItem() { }

    /// <summary>Gets or sets the relative share of the angle left after gaps.</summary>
    /// <value>Zero through one million, default 1. Zero leaves the command available in list mode only.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite or outside the range.</exception>
    /// <remarks>Changing the weight cancels pending selection and invalidates the owning menu.</remarks>
    [DefaultValue(1d)]
    public double Weight
    {
        get => weight;
        set
        {
            if (!double.IsFinite(value) || value is < 0 or > 1_000_000)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (weight == value) return;
            weight = value;
            (AccessibilityOwnerControl as PieMenu)?.ItemsChanged();
        }
    }
}
