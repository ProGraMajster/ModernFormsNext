namespace ModernFormsNext;

/// <summary>Specifies whether an application requests CPU or GPU rendering.</summary>
public enum RenderingMode
{
    /// <summary>Lets the framework choose the mode. Currently selects software.</summary>
    Auto,
    /// <summary>Uses CPU raster rendering.</summary>
    Software,
    /// <summary>Requests GPU rendering using the configured hardware technology.</summary>
    Hardware
}

/// <summary>Specifies the graphics technology for hardware rendering.</summary>
public enum HardwareRenderingBackend
{
    /// <summary>Uses the platform's preferred hardware technology.</summary>
    Auto,
    /// <summary>Uses desktop OpenGL through WGL on Windows.</summary>
    OpenGL,
    /// <summary>Uses OpenGL ES through EGL on Android.</summary>
    OpenGLES,
    /// <summary>Uses the optional Windows ANGLE OpenGL ES implementation backed by hardware Direct3D 11.</summary>
    AngleD3D11
}
