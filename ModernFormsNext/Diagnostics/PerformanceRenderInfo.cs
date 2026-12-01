using ModernFormsNext.Rendering;
using System.Text.Json.Serialization;

namespace ModernFormsNext.Diagnostics;

/// <summary>Contains copied rendering facts; unavailable native measurements remain nullable.</summary>
/// <remarks>No property retains a surface, native handle, window or control. Dimensions are explicitly logical or device pixels.</remarks>
public readonly record struct PerformanceRenderInfo
{
    /// <summary>Creates information for an unknown shared rendering path.</summary>
    public PerformanceRenderInfo() { }
    /// <summary>Gets the backend label supplied by the host.</summary>
    public string Backend { get; init; } = "Unknown";
    /// <summary>Gets the actual renderer label, rather than an inferred compositor capability.</summary>
    public string Renderer { get; init; } = "Skia";
    /// <summary>Gets the requested mode, or null for an unreported or borrowed canvas.</summary>
    public RenderingMode? RequestedMode { get; init; }
    /// <summary>Gets the requested hardware technology when reported.</summary>
    public HardwareRenderingBackend? RequestedHardwareBackend { get; init; }
    /// <summary>Gets the resolved rendering mode, or null when the host does not report it.</summary>
    public RenderingMode? ActiveMode { get; init; }
    /// <summary>Gets the actual GPU technology, when used and reported.</summary>
    public HardwareRenderingBackend? ActiveHardwareBackend { get; init; }
    /// <summary>Gets the configured fallback policy when reported.</summary>
    public RenderingFallbackPolicy? FallbackPolicy { get; init; }
    /// <summary>Gets the legacy projection of the requested renderer.</summary>
    [Obsolete("Use RequestedMode and RequestedHardwareBackend.")]
    [JsonPropertyOrder(-1)]
    public RenderingBackend? RequestedBackend {
        get => LegacyRenderingSelection.Project(RequestedMode, RequestedHardwareBackend);
        init {
            var selection = value is { } backend ? LegacyRenderingSelection.Resolve(backend) : (RenderingSelection?)null;
            RequestedMode = selection?.Mode;
            RequestedHardwareBackend = selection?.HardwareBackend;
        }
    }
    /// <summary>Gets the legacy projection of the active renderer.</summary>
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
    /// <summary>Gets a reported fallback reason, or null when no fallback occurred or was reported.</summary>
    /// <remarks>Auto currently selects Software directly; no GPU backend is attempted.</remarks>
    public string? FallbackReason { get; init; }
    /// <summary>Gets the structured cause when a window has fallen back to software.</summary>
    public RenderingFailureReason? FallbackCode { get; init; }
    /// <summary>Gets the framework acceleration capability.</summary>
    public PerformanceAcceleration Acceleration { get; init; }
    /// <summary>Gets the measured callback boundary.</summary>
    public PerformanceFrameBoundary Boundary { get; init; }
    /// <summary>Gets the logical-to-device scale when known; zero means unavailable.</summary>
    public double Scale { get; init; }
    /// <summary>Gets the logical viewport width; zero means unavailable or empty.</summary>
    public int LogicalWidth { get; init; }
    /// <summary>Gets the logical viewport height; zero means unavailable or empty.</summary>
    public int LogicalHeight { get; init; }
    /// <summary>Gets the backing width in device pixels, if reported.</summary>
    public int? PixelWidth { get; init; }
    /// <summary>Gets the backing height in device pixels, if reported.</summary>
    public int? PixelHeight { get; init; }
    /// <summary>Gets the reported pixel format.</summary>
    public string? PixelFormat { get; init; }
    /// <summary>Gets the backing stride in bytes, if reported.</summary>
    public int? RowBytes { get; init; }
    /// <summary>Gets known backing bytes; this is not total native or GPU memory.</summary>
    public long? BackingBytes { get; init; }
    /// <summary>Gets the actual native host attachment generation, if reported.</summary>
    public long? HostGeneration { get; init; }
    /// <summary>Gets the actual backing allocation generation, if reported.</summary>
    public long? BackingGeneration { get; init; }
    /// <summary>Gets whether this frame is explicitly offscreen.</summary>
    public bool IsOffscreen { get; init; }
    /// <summary>Gets actual repaint coverage independently from dirty requests.</summary>
    public PerformanceRedraw Redraw { get; init; }
    /// <summary>Gets GPU duration when a real provider supplies it. Current software paths report null.</summary>
    public TimeSpan? GpuDuration { get; init; }
    /// <summary>Gets a real presentation timestamp when supplied. Current backends report null.</summary>
    public TimeSpan? PresentationTimestamp { get; init; }
    /// <summary>Gets CPU wall time spent in the native presentation call, when measured.</summary>
    /// <remarks>
    /// Windows measures its synchronous GDI transfer or WGL buffer swap while profiling is enabled.
    /// The value describes the duration of the call and cannot identify GPU execution or desktop composition.
    /// Other backends report null. The copied value can be read from detached snapshots on any thread.
    /// </remarks>
    public TimeSpan? PresentationCpuTime { get; init; }

    /// <summary>Gets elapsed CPU-side time to initialize graphics resources, when measured on this frame.</summary>
    public TimeSpan? GpuInitializationCpuTime { get; init; }

    /// <summary>Gets elapsed CPU-side time in the graphics flush call, when measured.</summary>
    public TimeSpan? GpuFlushCpuTime { get; init; }

    /// <summary>Gets elapsed CPU-side time in the graphics submit call, when measured.</summary>
    public TimeSpan? GpuSubmitCpuTime { get; init; }
    /// <summary>Gets a provider's GPU context reset count, if supported.</summary>
    public long? GpuContextResetCount { get; init; }
}
