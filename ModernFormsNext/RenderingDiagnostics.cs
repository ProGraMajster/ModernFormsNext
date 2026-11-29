namespace ModernFormsNext;

/// <summary>Controls what a window does after its explicitly requested GPU renderer fails.</summary>
public enum RenderingFallbackPolicy
{
    /// <summary>Stops GPU presentation after recovery is exhausted and exposes the failure in window diagnostics.</summary>
    Disabled,
    /// <summary>Repaints the window with the supported software renderer after recovery is exhausted.</summary>
    Software
}

/// <summary>Reports the availability of a concrete renderer for a window.</summary>
public enum RenderingAvailability
{
    /// <summary>The platform or current window configuration cannot use the renderer.</summary>
    Unsupported,
    /// <summary>The renderer can be tried, but this window has never successfully presented with it.</summary>
    NotProbed,
    /// <summary>The renderer is available to the window.</summary>
    Available,
    /// <summary>An attempt failed and the renderer is disabled for the lifetime of this window.</summary>
    Failed
}

/// <summary>Identifies why GPU rendering failed for an individual window.</summary>
public enum RenderingFailureReason
{
    /// <summary>No failure has been reported.</summary>
    None,
    /// <summary>The platform or current window configuration does not support GPU rendering.</summary>
    UnsupportedConfiguration,
    /// <summary>The platform did not provide a supported hardware implementation.</summary>
    HardwareUnavailable,
    /// <summary>The native rendering context or drawing surface could not be initialized.</summary>
    InitializationFailed,
    /// <summary>The native rendering context or drawable was lost.</summary>
    ContextLost,
    /// <summary>The platform failed to submit or swap a completed frame.</summary>
    PresentationFailed
}

/// <summary>Describes features of the active window renderer.</summary>
[Flags]
public enum RenderingCapabilities
{
    /// <summary>No active renderer capabilities are known.</summary>
    None = 0,
    /// <summary>Drawing uses a hardware graphics device.</summary>
    HardwareAcceleration = 1,
    /// <summary>The renderer can preserve pixels outside the damaged region.</summary>
    PartialRedraw = 2
}

/// <summary>Contains copied renderer diagnostics for one window.</summary>
/// <remarks>
/// Read the snapshot on the window's UI thread. The value can be retained independently
/// of the window. It contains no platform handles, controls, or graphics resources.
/// </remarks>
public readonly record struct RenderingDiagnostics
{
    /// <summary>Gets the application policy requested for this window.</summary>
    public RenderingBackend RequestedBackend { get; init; }
    /// <summary>Gets the concrete renderer active for this window, or null before initialization or after a terminal failure.</summary>
    public RenderingBackend? ActiveBackend { get; init; }
    /// <summary>Gets capabilities of the active renderer.</summary>
    public RenderingCapabilities Capabilities { get; init; }
    /// <summary>Gets the most recent rendering failure, including the cause of software fallback when applicable.</summary>
    public RenderingFailureReason FailureReason { get; init; }
    /// <summary>Gets optional driver or platform details about the failure.</summary>
    public string? FailureDetails { get; init; }
    /// <summary>Gets the graphics device name reported by the driver, when available.</summary>
    public string? DeviceName { get; init; }
    /// <summary>Gets the graphics vendor reported by the driver, when available.</summary>
    public string? Vendor { get; init; }
    /// <summary>Gets the graphics version string supplied by the driver, when available.</summary>
    public string? DriverVersion { get; init; }
}
