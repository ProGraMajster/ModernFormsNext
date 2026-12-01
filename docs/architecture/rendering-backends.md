# Rendering backends

Software remains the default. Applications may opt into Windows WGL/OpenGL,
Windows ANGLE/D3D11, or experimental Android EGL/OpenGL ES through the
existing control paint pipeline.
[GPU workstream #46](https://github.com/ProGraMajster/ModernFormsNext/issues/46)

## Configure once at startup

```csharp
using ModernFormsNext;

Application.ConfigureRendering(new RenderingOptions {
    Mode = RenderingMode.Hardware,
    HardwareBackend = HardwareRenderingBackend.Auto,
    FallbackPolicy = RenderingFallbackPolicy.Software
});
Application.Run(new MainForm());
```

Set `Mode = RenderingMode.Software` to force raster, or omit configuration to
use `RenderingMode.Auto`. Currently Auto selects software directly. Hardware
mode with `HardwareRenderingBackend.Auto` asks the platform for its preferred
hardware technology. It selects OpenGL on Windows and OpenGL ES on Android.
A specific hardware request tries only that technology. The default fallback
policy is `Disabled`. Set `Software` to allow a failed hardware renderer to
transition to raster after any bounded recovery attempt.

A concrete hardware technology requires Hardware mode. Undefined enum values
throw `ArgumentOutOfRangeException`. Conflicting legacy and modern options
throw `ArgumentException` when applied, regardless of assignment order.
Software and Auto ignore the fallback policy. An invalid configuration leaves
the previously copied selection intact.

Configure on the startup thread before constructing a Form, calling `Run`, or
initializing a platform backend. On Android, use the application bootstrap
before `AndroidWindowKit.Initialize`. The framework copies the values and
freezes the policy at rendering or platform initialization. `ConfigureRendering`
throws `InvalidOperationException` after that point, including after the last
window closes. New TestHost scopes start with their own automatic policy.

`Application.RenderingDiagnostics` is a thread-safe aggregate. A single active
mode or technology is shown when the active windows agree. Mixed mode or
technology is nullable. `WindowBase.RenderingDiagnostics` exposes the selected
renderer, last typed failure, capabilities, and driver details on the UI thread.
A hardware request becomes active after a successful frame submission.
`GetRenderingModeAvailability` and `GetHardwareRenderingBackendAvailability`
separately inspect mode support and the technology candidate without creating a
context. A candidate may be `NotProbed` until its first attempt.

ControlGallery accepts `--software` and `--opengl` as startup examples.
The [migration guide](../migrations/1.12.1-to-2.0.0.md#rendering-configuration)
describes the compatibility layer.

## Opt into Windows ANGLE/D3D11

Add the native package directly to a Windows application that selects ANGLE.
The Windows backend package does not acquire ANGLE transitively. Use the
audited package version exactly:

```xml
<PackageReference Include="Avalonia.Angle.Windows.Natives" Version="[2.1.27548.20260419]" />
```

```csharp
Application.ConfigureRendering(new RenderingOptions {
    Mode = RenderingMode.Hardware,
    HardwareBackend = HardwareRenderingBackend.AngleD3D11,
    FallbackPolicy = RenderingFallbackPolicy.Software
});
```

The native-only package supplies `av_libglesv2.dll` for `win-x64`, `win-x86`,
and `win-arm64`. Keep the resolved native asset in the application distribution:
the backend accepts the matching RID asset under `runtimes/<rid>/native` or
the loose DLL beside the application. For single-file publishing, keep the
audited DLL outside the bundle at one of these locations. Retain the package's
license and applicable third-party notices when redistributing.

The loader verifies the file against the audited RID hash and uses the Windows
system directory for system dependencies. A missing, changed, or already
loaded conflicting DLL reports `HardwareUnavailable` during the first attempt.
ANGLE selects a hardware D3D11 device and verifies its DXGI adapter. If ANGLE
is unavailable, the configured policy either permits the software renderer or
reports the hardware failure. A request for ANGLE does not select WGL.

The backend supports opaque client areas. Layered windows and extended native
glass remain outside hardware scope. Test x86 and ARM64 on target hardware
before treating those package assets as qualified. Package upgrades require
a new native dependency, license, checksum, and compatibility audit.
[S02-f3 audit and qualification](../development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-F3-REPORT.md)

## Before and after

Before this extraction, WindowBase.DoPaint discovered IFramebufferPlatformSurface, called Lock,
mapped PixelFormat, built SKImageInfo and called SKSurface.Create with a native pointer and stride.
At the end of the callback, its using declarations disposed profiling, Skia and then the locked
framebuffer. Native presentation was already a separate responsibility.

```mermaid
flowchart TD
    P[Application mode and technology] --> B[IRenderingBackend]
    B --> S[IWindowRenderSurface: window-owned adapter]
    W[WindowBase paint orchestration] --> S
    S --> F[IRenderFrame: scoped canvas and metadata]
    F --> C[Existing control painters: PaintEventArgs and SKCanvas]
    C --> D[Complete drawing; dispose frame]
    D --> N[Existing native presentation]
    N --> WIN[Windows framebuffer / GDI]
    N --> AND[Android bitmap / SKCanvasView]
    N --> GPU[Platform GPU target: WGL, ANGLE, or Android EGL]
    N --> TEST[Headless snapshot copy]
```

The rendering contracts are internal to the framework, in ModernFormsNext.Rendering. They do not
expose a native window handle, GPU context, device, texture or swapchain. SKCanvas and SKImageInfo
are deliberate Skia-facing drawing contracts already used by PaintEventArgs. No control API changed.

- IRenderingBackend owns selection/diagnostic identity and creates window adapters. The resolver
  is Application.GetRenderingBackend; there is one instance per application runtime.
- IWindowRenderSurface belongs to WindowBase and borrows ITopLevelImpl. It acquires current
  presentation backing for a logical damage rectangle; it never owns or disposes the platform window.
- IRenderFrame leases the canvas, SKImageInfo, logical size, scale, damage and detached diagnostic
  metadata. ImageInfo dimensions are actual backing pixels, not recomputed logical dimensions.
- The Software implementation alone knows framebuffer address, row bytes, pixel-format mapping,
  memory-backed SKSurface construction and release order.

WindowBase keeps paint orchestration: window background, window border (temporary scale/save),
window OnPaint, content clip, adapter background, adapter paint, then optional diagnostics overlay.
The profiler's save/restore still removes the content clip before the window-wide HUD. Native
logical damage still becomes floor(left/top * scale), ceil(right/bottom * scale) device bounds.
Control renderers receive no selection enum and do not branch on renderer identity.

## Ownership, resize and failures

The software window adapter borrows its framebuffer and canvas per paint.
Every software AcquireFrame enumerates the current ITopLevelImpl.Surfaces and locks its current software
surface. This is essential: Android replaces presentations and TestHost exposes capture surfaces
only inside the capture callback. Resize and scale are read again with each acquisition; no second
window lifecycle or notification subscription is necessary.

The Software surface reuses internal resource holders in a small free list. Nested native paints
use distinct holders, preserving reentrancy. Each acquisition creates one small, separate lease;
its reference is permanently revoked before resource release. An old lease can never draw into or
dispose a later frame that reused the holder. Steady-state painting creates no new backend, resolver,
resource holder, collection or delegate. The allocation regression compares the complete acquisition
against the previous raster path without relaxing its threshold. SKSurface and ILockedFramebuffer
retain their previous per-paint lifetime. A borrowed canvas must never escape its using scope.

Complete seals successful drawing and prevents further canvas acquisition from that frame.
Software raster writes are already in the backing memory. Dispose retires Skia and then unlocks
the framebuffer, after inner profiler scopes have unwound. This retains the prior timing boundary.
On paint/overlay/acquisition failure, the same disposal path always releases any acquired lock.
If Skia disposal fails, framebuffer disposal still runs; platform exceptions are propagated.
The existing nested-finally policy can let a cleanup exception replace an earlier paint exception.

ILockedFramebuffer has no abort operation. Its disposal therefore preserves the existing platform
policy even after a paint exception: Windows may submit already-written partial pixels; Android
presents only if its enclosing native callback completes and its presentation is still current.
This phase does not invent transactional rollback, pixel copies or GPU-style fences.

Hide retains the managed adapter. Show, resize, DPI changes and Android recreation cause subsequent
acquisitions to observe the current surface. Close or managed Dispose retires the adapter and
prevents later acquisition. An already active frame is released by its own paint stack, not
prematurely by adapter disposal. Platform-owned backing must remain valid for the synchronous
paint callback under its existing ownership contract. No background rendering thread is introduced.
Surface acquisition and live frame reads/completion/disposal verify the creating thread. Completed
leases reject canvas and metadata access; disposed leases stay unusable even after another acquisition.

## Native presentation

### Windows

WindowImpl's existing surfaces expose FramebufferManager. WM_PAINT obtains a clipped BeginPaint
DC and damage rectangle. The manager locks its existing RAM backing and recreates it only when the
actual client pixel dimensions change. SoftwareRenderingBackend wraps that memory in Skia Raster.

LockedFramebuffer disposal calls DrawAndUnlock: StretchDIBits transfers the damaged top-down DIB
band during WM_PAINT; the existing SetDIBitsToDevice path applies outside that scope. The monitor
lock is released in finally. HWND creation, DIB allocation, DPI handling, popups and native invalidation
are unchanged. Native timing remains CPU GDI submission, not DWM display completion or GPU time.

### Android

AndroidWindowImpl exposes the active AndroidActivityHost.Presentation.Framebuffer. The presentation
resizes its software bitmap before calling WindowBase.Paint. The shared Software adapter renders
into it, then the existing AndroidSkiaHostView/SKCanvasView callback draws the bitmap to Android's
canvas using the existing density conversion.

The native Presentation.Current check still gates painting and submission on Activity ownership,
window visibility and PresentationEpoch. Recreation retires NativeSurfaces and attaches a new
presentation; the renderer resolves that new surface at the next acquisition. Insets, density,
popup/modal ownership, demand-driven invalidation, Choreographer, IME and accessibility stay in
their existing systems. Android already requests full native window paints; this refactor does
not claim to introduce partial Android presentation. The declared minimum remains API 23.

### Hardware targets

Windows WGL and ANGLE use the same isolated child HWND design and leave the
top-level HWND available to GDI fallback. ANGLE binds an EGL/OpenGL ES 3
context backed by D3D11. Android EGL submits an OpenGL ES 3 Ganesh frame to a
hardware-composited TextureView beneath the input view and native view band.
The [Android backend guide](../android-backend.md#opt-in-opengl-es)
describes EGL surface ownership and recovery. All targets consume the original
window paint callback and use UI-thread leases. Hardware redraw covers the
complete current framebuffer. Resize updates its generation and stale frames
are never swapped.

## Headless and offscreen raster policy

Headless Form and popup captures call the same WindowBase callback with a temporarily exposed
SnapshotFramebuffer. They therefore exercise the new Software adapter, including chrome, damage,
format, scaling and exception cleanup. The snapshot owns its detached byte copy, not a native lease.

Standalone offscreen bitmaps are intentionally simpler than presented windows:

- Control back buffers and clipped damage caches use SKBitmap/SKCanvas.
- Designer RuntimeControlPainter uses a bounded bitmap and existing control painting.
- Designer export and PrintDocument raster pages own their bitmap/canvas explicitly.
- PictureBox decoding/scaling and RenderedSnapshot PNG encoding remain bitmap operations.
- SkiaControlSurface draws into a caller-owned canvas; it owns neither that canvas nor presentation.

These paths do not need a fake window or another rendering API. They do not resolve a GPU backend.
Borrowed-canvas diagnostics remain unknown unless a real enclosing host supplies facts; the framework
does not infer GPU acceleration from an arbitrary SKCanvas.

## Diagnostics

The existing PerformanceProfiler remains the single recorder. PerformanceRenderInfo records requested and active mode and hardware technology separately.
Software records the actual backing and damage coverage. Fallback records the typed cause.
The legacy fields remain available for existing evidence readers. CPU submission measures
the native call, including WGL or EGL swap when profiled. The Windows GPU targets
also record elapsed CPU-side initialization, Ganesh flush, and Ganesh submit.
GPU execution and compositor timing remain unavailable without a measurement provider.

The existing PlatformRenderInfo/native scope still supplies Windows/Android/Headless host identity,
host/backing generation and supported presentation CPU measurements. Merge preserves the renderer
identity when a later native presentation update arrives. Profiling-disabled paint does not build
diagnostic snapshots. No native handle or rendering object escapes through the records.

## Future boundaries and deliberate non-goals

The resolver is the future capability-selection insertion point. A later implementation can adapt
other objects from ITopLevelImpl.Surfaces while keeping controls and PaintEventArgs unchanged.
Internal interfaces may evolve when a real accelerated backend exposes concrete requirements;
this is not a public plugin registration or binary compatibility promise for external renderers.

Neither public configuration nor internal contracts mention Ganesh, Graphite or a native GPU API.
A Ganesh-to-Graphite implementation change should stay behind the frame/backend boundary, subject
to Skia continuing to provide the required SKCanvas painting API. Graphite integration is untested.

Native view composition (#60) stays with window/presentation ownership. A future Media implementation
can add internal resource-sharing contracts without leaking textures or native handles to controls.
Texture sharing, synchronization, composition ordering and zero-copy transport are not implemented
or guaranteed by this phase.

Vulkan feasibility and its platform integrations are planned separately. The
current GPU paths use the normal UI thread, control tree, and scheduling policy.
[GPU delivery plan](../development/2.0.0/MASTER-PLAN.md#gpu-delivery-in-s02)
