namespace ModernFormsNext.Rendering;

internal readonly record struct RenderingSelection(RenderingMode Mode,
    HardwareRenderingBackend HardwareBackend = HardwareRenderingBackend.Auto,
    RenderingFallbackPolicy FallbackPolicy = RenderingFallbackPolicy.Disabled);

internal readonly record struct ActiveRenderingSelection(RenderingMode? Mode,
    HardwareRenderingBackend? HardwareBackend = null);

// A projection of the canonical selection for the 1.12.1 API and existing frame records.
#pragma warning disable CS0618
internal static class LegacyRenderingSelection
{
    internal static RenderingSelection Resolve(RenderingBackend value) => value switch {
        RenderingBackend.Auto => new(RenderingMode.Auto),
        RenderingBackend.Software => new(RenderingMode.Software),
        RenderingBackend.Gpu => new(RenderingMode.Hardware),
        RenderingBackend.OpenGL => new(RenderingMode.Hardware, HardwareRenderingBackend.OpenGL),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown rendering backend.")
    };

    internal static RenderingBackend? Project(RenderingMode? mode, HardwareRenderingBackend? hardware) => mode switch {
        RenderingMode.Auto => RenderingBackend.Auto,
        RenderingMode.Software => RenderingBackend.Software,
        RenderingMode.Hardware when hardware == HardwareRenderingBackend.OpenGL => RenderingBackend.OpenGL,
        RenderingMode.Hardware => RenderingBackend.Gpu,
        _ => null
    };
}
#pragma warning restore CS0618
