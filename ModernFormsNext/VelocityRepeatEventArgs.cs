using System;

namespace ModernFormsNext;

/// <summary>Describes one non-overlapping interval of signed movement on the UI thread.</summary>
public sealed class VelocityRepeatEventArgs : EventArgs
{
    internal VelocityRepeatEventArgs(double rate, TimeSpan elapsed) => (Rate, Elapsed) = (rate, elapsed);

    /// <summary>Gets the normalized signed rate held over this interval.</summary>
    public double Rate { get; }

    /// <summary>Gets the monotonic interval, or 100 ms for a single accessible nudge.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Gets signed seconds at full speed. Multiply by the application's units per second.</summary>
    public double Distance => Rate * Elapsed.TotalSeconds;
}
