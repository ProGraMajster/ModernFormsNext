# Windows retained Ganesh backing for partial Form painting

The [#651](https://github.com/ProGraMajster/ModernFormsNext/issues/651) pilot owns a persistent GPU surface for eligible stock, opaque Forms in the existing WGL and ANGLE Ganesh targets. It accepts logical damage only when the previous generation completed successfully and has the same logical size, DPI scale, and pixel extent. First use, resize, a rejected or skipped frame, reentrant paint, and device or drawable changes require a complete paint before the next partial update. Custom top-level painters and diagnostic decoration keep the existing drawing path.

The 16 MiB per-window and 48 MiB process limits account for the owned color surfaces. GPU residency and driver scratch have independent lifetimes. Every native swap still copies the complete retained image to the acquired drawable using the existing context. The prototype is disabled by default.

## Qualification

52 focused tests passed, including real-Form retained raster parity, a simulated persistent hardware backing, an alternating hardware backing, failed submissions, reentrant acquisition, and geometry and scale changes. The Release PerformanceLab build passed with zero warnings and errors.

The first native probe failed its screen marker check before establishing window ownership. The corrected probe observed the expected owned pixels but still recorded full paint for a localized edit. A WGL trace showed a managed request of (23, 25, 32, 30) at 96 DPI, a preserved backing and a matching predecessor. Win32 BeginPaint clipped the parent GDI rectangle to empty behind the hardware child. Reading the native update rectangle before GDI clipping enabled the partial paint without changing the existing Software DC, exposure, or full-swap paths.

| Backend, RTX 5090 at 96 DPI | Initial full paint | Local update | Independent child exposure | Resize to the next backing generation |
| --- | --- | --- | --- | --- |
| WGL | Pass | Partial, expected changed and untouched pixels | Full, expected pixels | Full, expected pixels |
| ANGLE/D3D11 | Pass | Partial, expected changed and untouched pixels | Full, expected pixels | Full receipt in generation 2 at 384 pixels wide. Both owned screen positions remained white until the fixture timed out. |

The result is from source fd5dc306c417be206e210a16e53d09e04a3a86f7. WGL passed the four-phase native probe. ANGLE's resize failure leaves its native qualification open. Compare retained and current drawing in the same resize workload and observe the retained source and native destination before the swap to locate the first incorrect image. No GPU timing, upload savings, or physical scanout comparison was captured.

## Evidence

- Final Windows trials: 2.0.0/S02-g1-retained-form-damage/20261210-171602, five verified files, SHA256SUMS digest 22ca60946cb7c6a88740d7e59506bd0cf0fcc6692ddc208da413467773df9793.
- GDI clipping trace: 2.0.0/S02-g1-retained-form-damage/20261210-171433-trace, four files, SHA256SUMS digest 768f64d04212874b7d3914c611fde8ccd988563663fc91e14c9b8d9fb28b4487.
- Earlier attempts: 2.0.0/S02-g1-retained-form-damage/20261210-170508, three files, SHA256SUMS digest 36b8289ca2a9f3fab17737c0a349c0ab75a4970671b6c1e1c6528ed90f988de2; 2.0.0/S02-g1-retained-form-damage/20261210-170839, five files, SHA256SUMS digest fb0ed39d972f5ebc1c975c3596db27d1208920e92dd7fa79f5d6514589a30d68.

Reproduction: build [PerformanceLab](../../../samples/ModernFormsNext.PerformanceLab/README.md) with its optional ANGLE dependency and run `--retained-form-probe opengl` or `--retained-form-probe angle` followed by `--output` and a new filename.

## ANGLE resize diagnosis and requalification

The diagnostic replay used draft source aae8f4297a5a526c618868dc2252bea4311a6e82 with an isolated trace. The parent HWND, child HWND and Skia wrapper reached 384 × 208 while the bound EGL surface still reported 320 × 180. The GL viewport had already grown by the time the renderer submitted. Before swap, both the retained source and the destination produced the expected DarkOrange and Blue samples. The same-scene direct ANGLE control also produced the expected destination pixels. ANGLE reported 384 × 208 only after its successful swap, and both owned desktop positions remained white. [Pinned ANGLE presentation and resize source](https://github.com/AvaloniaUI/angle/blob/1c89805903c1482166356d3b950d474973180e61/src/libANGLE/renderer/d3d/SurfaceD3D.cpp)

The [resize fix](https://github.com/ProGraMajster/ModernFormsNext/commit/b711ff18dcc977c1fe41685ee1caa5b8997ad14e) queries the actual EGL extent on a pixel-size change. When that extent is stale, it releases the old Skia wrappers and recreates the EGL window surface on the same child HWND. The cleanup pbuffer keeps the EGL context live. The new surface must report the requested size before Skia wraps the default framebuffer. Ganesh resets its cached native GL state after the rebind. Normal ANGLE and retained ANGLE share that platform path. WGL keeps its existing drawable path.

Exact candidate 8e538e16b43e14ce3c12ddbb179e2a9b49179694 passed the following serialized cases on RTX 5090 at 96 DPI, with Software fallback disabled.

| Renderer | Initial paint | Local change | Child exposure | Grow to 384 × 208 | Shrink to 320 × 180 | Matching owned samples |
| --- | --- | --- | --- | --- | --- | ---: |
| WGL retained | Full | Partial | Full | Full, generation 2 | Full, generation 3 | 11 |
| ANGLE retained | Full | Partial | Full | Full, generation 2 | Full, generation 3 | 11 |
| ANGLE direct | Full | Full | Full | Full, generation 2 | Full, generation 3 | 11 |

All three grow cases checked the newly exposed ForestGreen marker beyond the original 320-pixel width. The grow and shrink receipts identify the new generations. These tests establish scoped desktop-composition correctness. A controlled timing comparison, physical DPI transition and broader adapter and driver coverage remain open.

The diagnosis archive is 2.0.0/S02-g1-retained-form-damage/20261210-175247-angle-resize-trace. Its manifest verifies eight files and has SHA-256 5c7bab617b0a384f9c07bf12d4456a8bb13307fc38db1ff3d84d95894dd5d8e5. The follow-up archive is 2.0.0/S02-g1-retained-form-damage/20261210-175850-angle-resize-fixed. Its manifest verifies four files and has SHA-256 304f09720bb77c262b61122d989af51ec87da6377fdefe7a34abd83ff0ea5183.

The supported probe inputs are opengl, angle and angle-direct. ANGLE direct uses the same scene with retention disabled. [Benchmark program and registry](PERFORMANCE-BENCHMARKS.md#rendering-composition-qualification)

## Platform follow-ups

| Path | Current boundary | Evidence required before opt-in |
| --- | --- | --- |
| Android EGL/GLES | AndroidWindowImpl.Invalidate discards the rectangle at the host boundary. AndroidActivityHost requests the full client, and AndroidEglContext already queries the EGL surface extent. | Accumulate logical damage per attached presentation epoch and force a complete update on a dropped request or replaced surface. Verify a private Ganesh backing and the full TextureView transfer on physical Android, with resize, DPI, Activity recreation, native overlays, popup stacking and a separate Software comparison. |
| Ganesh Direct3D 12 | The experimental target acquires the current flip-discard image and submits with its existing fence and ownership contracts. | Keep retained draw storage distinct from swapchain images. Prove rendering and copy ordering, fence-backed retirement, resource pressure, resize/DPI and Software fallback under #578 before relying on partial paint. |
| Ganesh and Graphite Vulkan | Each acquired image has its own identity within a swapchain generation. The WSI proof is independent of graphics completion. | Use a generation-owned GPU image with ordered submission or a bounded image-repair history keyed by the acquired image. Preserve independent WSI retirement, resolve Graphite recorder ownership and qualify both engines on the accepted maintenance profile before admitting partial paint. |

The unfinished platform paths continue to draw complete frames. Existing production backend and release decisions remain in #46 and S02-g2/g3.
