namespace ModernFormsNext;

/// <summary>Represents the legacy combined renderer selection policy.</summary>
[Obsolete("Use RenderingMode and HardwareRenderingBackend.")]
public enum RenderingBackend
{
    /// <summary>Selects a supported renderer automatically. Currently selects Software.</summary>
    /// <remarks>Applications must not assume Auto will always select the same backend in future versions.</remarks>
    Auto = 0,
    /// <summary>Forces CPU raster rendering, useful for diagnostics, CI and visual comparisons.</summary>
    Software = 1,
    /// <summary>Requests the platform's preferred hardware renderer.</summary>
    Gpu = 2,
    /// <summary>Requests desktop OpenGL using Windows WGL and Skia Ganesh.</summary>
    OpenGL = 3
}
