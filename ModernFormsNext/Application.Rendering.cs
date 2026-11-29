using ModernFormsNext.Rendering;
using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Backend;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext;

public static partial class Application
{
    private static readonly object renderingSync = new();
    private static RenderingSelection renderingSelection;
    private static IRenderingBackend? renderingBackend;

    /// <summary>Gets the copied application-wide rendering policy. The default is Auto.</summary>
    /// <remarks>This read is thread-safe and does not initialize a renderer.</remarks>
    [Obsolete("Use RenderingDiagnostics.RequestedMode and RequestedHardwareBackend.")]
    public static RenderingBackend RequestedRenderingBackend
    {
        get => RenderingDiagnostics.RequestedBackend;
    }

    /// <summary>Gets the resolved renderer, or null when no single active renderer can be reported.</summary>
    /// <remarks>
    /// This thread-safe diagnostic read does not create a window or initialize rendering.
    /// With an explicit GPU request, use <see cref="WindowBase.RenderingDiagnostics"/> to distinguish
    /// uninitialized windows and windows that use different renderers.
    /// </remarks>
    [Obsolete("Use RenderingDiagnostics.ActiveMode and ActiveHardwareBackend.")]
    public static RenderingBackend? ActiveRenderingBackend
    {
        get => RenderingDiagnostics.ActiveBackend;
    }

    /// <summary>Gets the copied application policy and renderer values shared by its active windows.</summary>
    /// <remarks>
    /// A mixed mode or technology is reported as null. Read window diagnostics for device and failure information.
    /// This thread-safe read does not create a window or initialize rendering.
    /// </remarks>
    public static RenderingDiagnostics RenderingDiagnostics
    {
        get {
            lock (renderingSync) {
                var active = renderingBackend?.Active ?? default;
                return new() {
                    RequestedMode = renderingSelection.Mode, RequestedHardwareBackend = renderingSelection.HardwareBackend,
                    FallbackPolicy = renderingSelection.FallbackPolicy, ActiveMode = active.Mode, ActiveHardwareBackend = active.HardwareBackend,
                    Capabilities = active.Mode switch {
                        RenderingMode.Software => RenderingCapabilities.PartialRedraw,
                        RenderingMode.Hardware => RenderingCapabilities.HardwareAcceleration,
                        _ => RenderingCapabilities.None
                    }
                };
            }
        }
    }

    /// <summary>Copies application-wide rendering options before backend initialization.</summary>
    /// <param name="options">The options to copy. Auto is the default and currently selects Software.</param>
    /// <remarks>
    /// Call on the startup thread before constructing a Form, calling Run, or initializing a
    /// Windows/Android platform backend. The choice freezes at renderer initialization or platform
    /// backend initialization, whichever occurs first. Later option mutations have no effect.
    /// Closing all windows does not unfreeze the choice. Graphics initialization is deferred until painting.
    /// The supported TestHost scopes and restores this state together with its application runtime.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Options is null.</exception>
    /// <exception cref="ArgumentException">The options combine conflicting policies or request a GPU technology outside Hardware mode.</exception>
    /// <exception cref="InvalidOperationException">A renderer or platform backend is already initialized.</exception>
    /// <example><code>
    /// Application.ConfigureRendering(new RenderingOptions { Mode = RenderingMode.Software });
    /// Application.Run(new MainForm());
    /// </code></example>
    public static void ConfigureRendering(RenderingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        lock (renderingSync) {
            // Public backend.Initialize can install windowing services without registering
            // Current. Honor that existing service boundary too; TestHost scopes both paths.
            if (renderingBackend is not null ||
                (!TestWindowFactoryScope.HasActiveFactory &&
                    (WindowKitBackendRegistry.Current?.IsInitialized == true ||
                     AvaloniaGlobals.GetService<IWindowingPlatform>() is not null)))
                throw new InvalidOperationException("Rendering must be configured before backend initialization or the first window.");
            renderingSelection = options.CopySelection();
        }
    }

    internal static IRenderingBackend GetRenderingBackend()
    {
        lock (renderingSync)
            return renderingBackend ??= renderingSelection.Mode == RenderingMode.Hardware
                ? new GpuRenderingBackend(renderingSelection)
                : new SoftwareRenderingBackend(renderingSelection);
    }
}
