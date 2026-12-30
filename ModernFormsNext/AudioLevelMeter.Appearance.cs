using System.ComponentModel;
using SkiaSharp;

namespace ModernFormsNext;

public sealed partial class AudioLevelMeter
{
    /// <summary>The growth axis, rightward or upward.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(Orientation.Horizontal)]
    public Orientation Orientation
    {
        get;
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            Invalidate();
        }
    } = Orientation.Horizontal;

    /// <summary>Draw supplied bands symmetrically instead of channel bars.</summary>
    [DefaultValue(false)]
    public bool MirroredSpectrum
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    } = false;

    /// <summary>Map amplitude with log10(1 + 9x) before laying out segments.</summary>
    [DefaultValue(false)]
    public bool Logarithmic
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    } = false;

    /// <summary>Show channel names when space permits.</summary>
    [DefaultValue(true)]
    public bool ShowLabels
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    } = true;

    /// <summary>Blend segment colors below the warning threshold.</summary>
    [DefaultValue(true)]
    public bool Gradient
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    } = true;

    /// <summary>Maximum segments per bar, from 1 to 128.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(24)]
    public int Segments
    {
        get;
        set
        {
            if (value is < 1 or > 128)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            Invalidate();
        }
    } = 24;

    /// <summary>Gap in logical pixels, from 0 to 16.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(1)]
    public int SegmentSpacing
    {
        get;
        set
        {
            if (value is < 0 or > 16)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            Invalidate();
        }
    } = 1;

    /// <summary>Maximum display updates per second, from 1 to 240.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(60)]
    public int RefreshRate
    {
        get;
        set
        {
            if (value is < 1 or > 240)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            lock (gate)
            {
                if (wake?.IsEnabled == true)
                {
                    wake.Stop();
                    scheduled = false;
                    RequestFrame();
                }
            }
        }
    } = 60;

    /// <summary>Full-scale rise time in milliseconds, from 0 to 60000.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(0)]
    public int Attack
    {
        get;
        set
        {
            if (value is < 0 or > 60000)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            Invalidate();
        }
    } = 0;

    /// <summary>Full-scale fall time in milliseconds, from 0 to 60000.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(200)]
    public int Release
    {
        get;
        set
        {
            if (value is < 0 or > 60000)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            Invalidate();
        }
    } = 200;

    /// <summary>Peak and clip hold time in milliseconds, from 0 to 60000. Defaults to 500.</summary>
    /// <remarks>Only supplied maxima refresh the hold. A sustained above-threshold value
    /// stays flagged until a lower reading arrives and the hold has expired.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(500)]
    public int PeakHold
    {
        get;
        set
        {
            if (value is < 0 or > 60000)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            Invalidate();
        }
    } = 500;

    /// <summary>Full-scale peak fall time in milliseconds, from 1 to 60000.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(1000)]
    public int PeakDecay
    {
        get;
        set
        {
            if (value is < 1 or > 60000)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            Invalidate();
        }
    } = 1000;

    /// <summary>Inclusive linear warning threshold in (0, 1]. Clip takes precedence.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(0.75f)]
    public float WarningThreshold
    {
        get;
        set
        {
            if (!float.IsFinite(value) || value is <= 0 or > 1)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            Invalidate();
        }
    } = 0.75f;

    /// <summary>Inclusive linear clipping threshold in (0, 1].</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the supported range.</exception>
    [DefaultValue(1f)]
    public float ClipThreshold
    {
        get;
        set
        {
            if (!float.IsFinite(value) || value is <= 0 or > 1)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
            lock (gate)
                RequestFrame();
            Invalidate();
        }
    } = 1f;

    /// <summary>Optional base color override. Null uses the theme accent.</summary>
    [DefaultValue(null)]
    public SKColor? LevelColor
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    } = null;

    /// <summary>Optional warning color override. Null uses the theme warning.</summary>
    [DefaultValue(null)]
    public SKColor? WarningColor
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    } = null;

    /// <summary>Optional clip color override. Null uses red.</summary>
    [DefaultValue(null)]
    public SKColor? ClipColor
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    } = null;
}
