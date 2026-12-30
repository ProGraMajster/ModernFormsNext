using System;

namespace ModernFormsNext;

/// <summary>Creates UI-thread repeat handlers for scrolling and preview seeking. The caller owns subscriptions.</summary>
public static class VelocityAdapters
{
    /// <summary>Creates a clamped scroll handler that preserves fractional movement between ticks.</summary>
    /// <param name="target">A live horizontal or vertical scroll axis.</param>
    /// <param name="unitsPerSecond">Positive finite scroll units per second at full rate.</param>
    /// <returns>A handler for one slider and target. Unsubscribe before disposing the target.</returns>
    /// <exception cref="ArgumentNullException">The target is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The speed is nonpositive or nonfinite.</exception>
    public static EventHandler<VelocityRepeatEventArgs> Scroll(ScrollProperties target, double unitsPerSecond)
    {
        ArgumentNullException.ThrowIfNull(target);
        Validate(unitsPerSecond, nameof(unitsPerSecond));
        double fraction = 0;
        return (_, e) =>
        {
            if (target.ParentControl is not { IsDisposed: false, Disposing: false }) return;
            int start = target.Value;
            double exact = Math.Clamp(start + fraction + e.Distance * unitsPerSecond, target.Minimum, target.Maximum);
            int next = (int)Math.Round(exact);
            fraction = exact - next;
            if (start != next) target.Value = next;
        };
    }

    /// <summary>Creates a relative preview handler. Deltas saturate at the last whole second representable by TimeSpan. The consumer clamps positions to its timeline.</summary>
    /// <param name="move">Receives a signed time delta. No playback service is retained by the control.</param>
    /// <param name="secondsPerSecond">Positive finite preview seconds per second at full rate.</param>
    /// <returns>A handler to attach to <see cref="VelocitySlider.Repeat"/>.</returns>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The speed is nonpositive or nonfinite.</exception>
    public static EventHandler<VelocityRepeatEventArgs> SeekPreview(Action<TimeSpan> move, double secondsPerSecond)
    {
        ArgumentNullException.ThrowIfNull(move);
        Validate(secondsPerSecond, nameof(secondsPerSecond));
        // Stay inside the last whole second to avoid rounding over the TimeSpan limit.
        double limit = Math.Floor(TimeSpan.MaxValue.TotalSeconds);
        return (_, e) => move(TimeSpan.FromSeconds(Math.Clamp(e.Distance * secondsPerSecond, -limit, limit)));
    }

    private static void Validate(double speed, string parameter)
    {
        if (!double.IsFinite(speed) || speed <= 0) throw new ArgumentOutOfRangeException(parameter);
    }
}
