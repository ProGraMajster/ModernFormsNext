using ModernFormsNext.AnimationRecipes;

namespace ModernFormsNext.Designing;

/// <summary>
/// Defines stable design-document identifiers for easing functions supplied by ModernFormsNext.
/// </summary>
/// <remarks>
/// Designer documents persist one of these identifiers instead of attempting to serialize the
/// runtime <c>Func&lt;float, float&gt;</c> delegate. Code generation maps the identifier back to the
/// corresponding built-in method or a validated curve token.
/// </remarks>
public static class KnownEasingDesignValue
{
    /// <summary>Gets suggested identifiers, including defaults for each direction, in display order.</summary>
    public static IReadOnlyList<string> Identifiers { get; } =
    [
        "Linear",
        "EaseIn",
        "EaseOut",
        "EaseInOut",
        "EaseOutCubic",
        "CubicIn",
        "CubicOut",
        "CubicInOut",
        "BounceOut",
        "EaseInOutCubic",
        .. new[] { "In", "Out", "InOut" }.SelectMany(direction => new[]
        {
            $"Sine:{direction}", $"Circular:{direction}", $"Power:{direction}:4",
            $"Power:{direction}:5", $"Exponential:{direction}:5", $"Back:{direction}:1.7",
            $"Elastic:{direction}:0.5:3", $"Bounce:{direction}:3"
        })
    ];

    /// <summary>Determines whether a value is a supported stable easing identifier.</summary>
    /// <param name="identifier">The identifier to validate.</param>
    /// <returns><see langword="true"/> when the identifier is known.</returns>
    public static bool IsKnown(string? identifier)
        => identifier is not null && (identifier.Contains(':')
            ? CurvePreset.TryRead(identifier, out _)
            : Identifiers.Contains(identifier, StringComparer.Ordinal));
}
