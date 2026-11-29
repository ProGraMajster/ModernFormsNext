using ModernFormsNext.Rendering;

namespace ModernFormsNext;

/// <summary>Configures rendering before platform initialization or construction of the first window.</summary>
/// <remarks>
/// Pass these options to <see cref="Application.ConfigureRendering"/> on the startup thread.
/// That method copies the values; later mutations do not affect existing or future windows.
/// Rendering selection is application-wide, not per window or per control.
/// </remarks>
public sealed class RenderingOptions
{
    private RenderingMode? mode;
    private HardwareRenderingBackend? hardwareBackend;
    private RenderingSelection? legacy;
    private RenderingFallbackPolicy fallbackPolicy;

    /// <summary>Initializes options with automatic renderer selection.</summary>
    public RenderingOptions() { }

    /// <summary>Gets or sets the requested mode. Auto currently resolves directly to Software.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined mode.</exception>
    public RenderingMode Mode
    {
        get => mode ?? legacy?.Mode ?? RenderingMode.Auto;
        set {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            mode = value;
        }
    }

    /// <summary>Gets or sets the technology to use in Hardware mode.</summary>
    /// <remarks>Specific technologies require <see cref="RenderingMode.Hardware"/> when the options are applied.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined technology.</exception>
    public HardwareRenderingBackend HardwareBackend
    {
        get => hardwareBackend ?? legacy?.HardwareBackend ?? HardwareRenderingBackend.Auto;
        set {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            hardwareBackend = value;
        }
    }

    /// <summary>Gets or sets the compatible legacy rendering policy.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined rendering backend.</exception>
    [Obsolete("Set Mode and HardwareBackend instead.")]
    public RenderingBackend Backend
    {
        get => LegacyRenderingSelection.Project(Mode, HardwareBackend)!.Value;
        set => legacy = LegacyRenderingSelection.Resolve(value);
    }

    /// <summary>Gets or sets how failed explicit GPU requests are handled. The default is Disabled.</summary>
    /// <remarks>Auto and Software select raster rendering directly and do not use this policy.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a defined fallback policy.</exception>
    public RenderingFallbackPolicy FallbackPolicy
    {
        get => fallbackPolicy;
        set {
            if (value is not RenderingFallbackPolicy.Disabled and not RenderingFallbackPolicy.Software)
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported rendering fallback policy.");
            fallbackPolicy = value;
        }
    }

    internal RenderingSelection CopySelection()
    {
        if (legacy is { } old && (mode is { } nextMode && nextMode != old.Mode ||
                                  hardwareBackend is { } nextHardware && nextHardware != old.HardwareBackend))
            throw new ArgumentException("Legacy Backend and modern rendering properties specify different policies.");
        if (Mode != RenderingMode.Hardware && HardwareBackend != HardwareRenderingBackend.Auto)
            throw new ArgumentException("A specific hardware backend requires Hardware rendering mode.");
        return new(Mode, HardwareBackend, FallbackPolicy);
    }
}
