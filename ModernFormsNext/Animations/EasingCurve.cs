using ModernFormsNext.AnimationRecipes;

namespace ModernFormsNext.Animations;

/// <summary>Chooses how a normalized curve is reflected in time and value.</summary>
public enum EasingDirection
{
    /// <summary>Use the base curve.</summary>
    In,
    /// <summary>Reflect the base curve about (0.5, 0.5).</summary>
    Out,
    /// <summary>Run In then Out, each over half the time and distance.</summary>
    InOut
}

/// <summary>An immutable, reusable mathematical easing with a data-only Designer identifier.</summary>
/// <remarks>
/// Sampling is independent of the UI thread and clock. Back and elastic can overshoot.
/// Bounce reverses within the unit interval. Assign the method group once per animation.
/// This describes a time function without velocity or physical spring state.
/// </remarks>
/// <example><code>
/// var curve = EasingCurve.Power(EasingDirection.InOut, 4);
/// var options = new AnimationOptions { Easing = curve.Sample };
/// button.TranslateTo(60, 0, options).Start(button);
/// </code></example>
public sealed class EasingCurve
{
    private readonly CurvePreset preset;

    internal EasingCurve(CurvePreset preset) => this.preset = preset;

    private static EasingCurve Create(CurveKind kind, EasingDirection direction, double parameter = 0, int count = 0)
    {
        if (!Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(direction));
        var data = new CurvePreset(kind, direction.ToString(), parameter, count);
        if (!data.Valid)
            throw new ArgumentOutOfRangeException(kind switch
            {
                CurveKind.Bounce => "bounces",
                CurveKind.Elastic when count is < 0 or > 8 => "oscillations",
                CurveKind.Elastic or CurveKind.Back => "amplitude",
                _ => "exponent"
            });
        return new(data);
    }

    /// <summary>Gets the canonical invariant token for an animation recipe or Designer easing field.</summary>
    /// <value>The family, direction and any parameters separated by colons.</value>
    public string Identifier => preset.ToString();

    /// <summary>Restores a parameterized curve from its exact <see cref="Identifier"/>.</summary>
    /// <param name="identifier">A canonical token, for example <c>Power:InOut:4</c>.</param>
    /// <returns>A reusable curve. No application code is evaluated.</returns>
    /// <exception cref="ArgumentException">The token is null, malformed or unsupported.</exception>
    public static EasingCurve Parse(string identifier)
        => CurvePreset.TryRead(identifier, out var data) ? new(data)
            : throw new ArgumentException("Expected a registered curve token.", nameof(identifier));

    /// <summary>Creates a quarter sine wave.</summary>
    /// <param name="direction">The reflection to apply.</param>
    /// <returns>A reusable normalized curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is undefined, nonfinite or outside its range.</exception>
    public static EasingCurve Sine(EasingDirection direction)
        => Create(CurveKind.Sine, direction);

    /// <summary>Creates a quarter circle.</summary>
    /// <param name="direction">The reflection to apply.</param>
    /// <returns>A reusable normalized curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is undefined, nonfinite or outside its range.</exception>
    public static EasingCurve Circular(EasingDirection direction)
        => Create(CurveKind.Circular, direction);

    /// <summary>Creates a power curve, including quartic (4) and quintic (5).</summary>
    /// <param name="direction">The reflection to apply.</param>
    /// <param name="exponent">1 to 16, inclusive. One gives linear motion.</param>
    /// <returns>A reusable normalized curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is undefined, nonfinite or outside its range.</exception>
    public static EasingCurve Power(EasingDirection direction, double exponent)
        => Create(CurveKind.Power, direction, exponent);

    /// <summary>Creates a normalized natural exponential.</summary>
    /// <param name="direction">The reflection to apply.</param>
    /// <param name="exponent">0 to 16, inclusive. Zero gives linear motion.</param>
    /// <returns>A reusable normalized curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is undefined, nonfinite or outside its range.</exception>
    public static EasingCurve Exponential(EasingDirection direction, double exponent)
        => Create(CurveKind.Exponential, direction, exponent);

    /// <summary>Creates a cubic with an optional initial undershoot in In mode.</summary>
    /// <param name="direction">The reflection to apply.</param>
    /// <param name="amplitude">0 to 4, inclusive. Zero gives cubic motion.</param>
    /// <returns>A reusable normalized curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is undefined, nonfinite or outside its range.</exception>
    public static EasingCurve Back(EasingDirection direction, double amplitude)
        => Create(CurveKind.Back, direction, amplitude);

    /// <summary>Creates a cubic with a sinusoidal excursion that can overshoot.</summary>
    /// <param name="direction">The reflection to apply.</param>
    /// <param name="amplitude">0 to 1, inclusive. Zero removes the wave.</param>
    /// <param name="oscillations">0 to 8 complete cycles per leg. Zero gives cubic motion.</param>
    /// <returns>A reusable normalized curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is undefined, nonfinite or outside its range.</exception>
    public static EasingCurve Elastic(EasingDirection direction, double amplitude, int oscillations)
        => Create(CurveKind.Elastic, direction, amplitude, count: oscillations);

    /// <summary>Creates a quadratic fall in Out mode with diminishing rebounds.</summary>
    /// <param name="direction">The reflection to apply.</param>
    /// <param name="bounces">0 to 8 rebounds per leg. Zero gives quadratic motion.</param>
    /// <returns>A reusable normalized curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is undefined, nonfinite or outside its range.</exception>
    public static EasingCurve Bounce(EasingDirection direction, int bounces)
        => Create(CurveKind.Bounce, direction, count: bounces);

    /// <summary>Evaluates the curve without scheduling or allocating a frame.</summary>
    /// <param name="progress">Finite elapsed fraction from zero to one, inclusive.</param>
    /// <returns>Exact endpoints and an unclipped intermediate value, rounded to single precision.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Progress is nonfinite or outside the unit interval.</exception>
    public float Sample(float progress)
    {
        if (!float.IsFinite(progress) || progress is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(progress));
        if (progress is 0 or 1)
            return progress;

        double t = progress;
        return (float)(preset.Direction switch
        {
            "In" => In(t),
            "Out" => Out(t),
            _ => t < 0.5 ? In(2 * t) / 2 : 1 - In(2 * (1 - t)) / 2
        });
    }

    // Use the half-angle and rationalized circle forms to retain small displacements.
    private double In(double t) => preset.Kind switch
    {
        CurveKind.Sine => 2 * Square(Math.Sin(Math.PI / 4 * t)),
        CurveKind.Circular => t * t / (1 + Math.Sqrt((1 - t) * (1 + t))),
        CurveKind.Power => Math.Pow(t, preset.Parameter),
        CurveKind.Exponential => ExponentialLeg(t, false),
        CurveKind.Back => t * t * (t - preset.Parameter * (1 - t)),
        CurveKind.Elastic => t * t * (t - preset.Parameter * double.SinPi(2 * preset.Count * t)),
        CurveKind.Bounce => BounceIn(t),
        _ => throw new InvalidOperationException()
    };

    // Evaluate the reflected forms directly. Subtracting In(1-t) from one would lose
    // the entire signal for very small t, particularly at the circular tangent.
    private double Out(double t) => preset.Kind switch
    {
        CurveKind.Sine => Math.Sin(Math.PI / 2 * t),
        CurveKind.Circular => Math.Sqrt(t * (2 - t)),
        CurveKind.Power => PowerOut(t),
        CurveKind.Exponential => ExponentialLeg(t, true),
        CurveKind.Back => t * (3 - 3 * t + t * t + preset.Parameter * Square(1 - t)),
        CurveKind.Elastic => t * (3 - 3 * t + t * t)
            - preset.Parameter * Square(1 - t) * double.SinPi(2 * preset.Count * t),
        CurveKind.Bounce => preset.Count == 0 ? t * t : t <= 0.5 ? 4 * t * t : 1 - BounceIn(1 - t),
        _ => throw new InvalidOperationException()
    };

    private double PowerOut(double t)
    {
        // The first three binomial terms retain float precision even when 1-t rounds to one.
        double p = preset.Parameter;
        return t < 1e-5
            ? p * t * (1 - (p - 1) * t * (0.5 - (p - 2) * t / 6))
            : 1 - Math.Pow(1 - t, p);
    }

    private double ExponentialLeg(double t, bool reflect)
    {
        double k = reflect ? -preset.Parameter : preset.Parameter;
        return Math.Abs(k) < 1e-12 ? t : ExpMinusOne(k * t) / ExpMinusOne(k);
    }

    private static double ExpMinusOne(double x)
        => Math.Abs(x) < 1e-5 ? x * (1 + x * (0.5 + x / 6)) : Math.Exp(x) - 1;

    private static double Square(double x) => x * x;

    private double BounceIn(double t)
    {
        if (preset.Count == 0)
            return t * (2 - t);
        if (t >= 0.5)
            return (2 * t - 1) * (3 - 2 * t);

        // Equal time slices in the rebound half. Each successive Out peak halves.
        double position = t * 2 * preset.Count;
        int index = (int)position;
        double u = position - index;
        return 4 * u * (1 - u) / (1 << (preset.Count - index));
    }
}
