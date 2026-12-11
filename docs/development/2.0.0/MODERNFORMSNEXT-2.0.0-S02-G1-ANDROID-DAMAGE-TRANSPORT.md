# S02-g1 Android logical damage transport

This slice of [#651](https://github.com/ProGraMajster/ModernFormsNext/issues/651) carries logical invalidation rectangles through `AndroidWindowImpl` and `AndroidActivityHost` for the owning Form or popup. The Activity host still requests rendering through `AndroidSkiaHostView`. Software and GPU paints still dispatch the full logical client rectangle through the existing WindowKit paint callback.

## Ownership and behavior

- The live window presentation owns one optional, bounded union in logical pixels. Requests are clipped against the confirmed client area. Empty or malformed requests remove the narrow damage hint for the pending paint.
- The pending hint resets on initial attachment, replacement, retirement, confirmed geometry or density changes, Activity stop, and configuration refresh. A retired presentation cannot consume damage from its replacement.
- The dispatcher consumes pending requests before invoking framework paint. A new invalidation raised during paint belongs to the next dispatch. The last dispatched logical hint is internal and does not certify damage on any native or retained backing.
- The same full paint entry point handles native draws with no framework invalidation, including renderer-driven refresh. Existing fallback, frame scheduling, Skia transforms, clipping, native views, and presentation lifetimes remain in their current paths.

## Validation and release boundary

The focused Android windowing and surface contract selection passed 56 tests. Six added cases cover clipped union and full dispatch, reentrant invalidation, size and density changes, malformed requests and retired epochs, and a host reset within the same presentation. The actual `net10.0-android` Release backend compiled with zero warnings and zero errors using .NET SDK 10.0.404 and the existing Android workload.

Physical Android pixel, device lifecycle, performance, and retained-backing qualification remain open. A future Android EGL/GLES or Vulkan retained drawable must account for native surface generations and contents, preserve full fallback on attachment or loss, and prove correctness before treating a logical union as a native damage region. See the [Rendering Engine 2.0 plan](MODERNFORMSNEXT-2.0.0-RENDERING-ENGINE-2.md) and [shared resource ownership work](https://github.com/ProGraMajster/ModernFormsNext/issues/652).
