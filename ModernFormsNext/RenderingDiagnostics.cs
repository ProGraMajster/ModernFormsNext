using ModernFormsNext.Rendering;
using System.Text.Json.Serialization;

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
    PresentationFailed,
    /// <summary>The native drawing surface could not be recovered while the graphics context remained usable.</summary>
    SurfaceLost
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
    /// <summary>Gets the application mode requested for this window.</summary>
    public RenderingMode RequestedMode { get; init; }
    /// <summary>Gets the requested hardware technology. Auto delegates the choice to the platform.</summary>
    public HardwareRenderingBackend RequestedHardwareBackend { get; init; }
    /// <summary>Gets the resolved rendering mode, or null while the mode is unresolved or failed.</summary>
    public RenderingMode? ActiveMode { get; init; }
    /// <summary>Gets the active GPU technology. Software and unresolved windows report null.</summary>
    public HardwareRenderingBackend? ActiveHardwareBackend { get; init; }
    /// <summary>Gets the copied policy governing a transition to software after GPU failure.</summary>
    public RenderingFallbackPolicy FallbackPolicy { get; init; }

    /// <summary>Gets or initializes the legacy projection of the requested policy.</summary>
    [Obsolete("Use RequestedMode and RequestedHardwareBackend.")]
    [JsonPropertyOrder(-1)]
    public RenderingBackend RequestedBackend {
        get => LegacyRenderingSelection.Project(RequestedMode, RequestedHardwareBackend)!.Value;
        init {
            var selection = LegacyRenderingSelection.Resolve(value);
            RequestedMode = selection.Mode;
            RequestedHardwareBackend = selection.HardwareBackend;
        }
    }
    /// <summary>Gets or initializes the legacy projection of the active renderer.</summary>
    [Obsolete("Use ActiveMode and ActiveHardwareBackend.")]
    [JsonPropertyOrder(-1)]
    public RenderingBackend? ActiveBackend {
        get => LegacyRenderingSelection.Project(ActiveMode, ActiveHardwareBackend);
        init {
            var selection = value is { } backend ? LegacyRenderingSelection.Resolve(backend) : (RenderingSelection?)null;
            ActiveMode = selection?.Mode;
            ActiveHardwareBackend = selection?.HardwareBackend is { } hardware && hardware != HardwareRenderingBackend.Auto ? hardware : null;
        }
    }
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
