# S02-g1 live composition resource ownership

The opt-in Windows composition path uses the same ledger for immutable CPU snapshots, cached GPU realizations, and retained color storage. A window keeps its ledger owner across drawable and context replacement. Each context gets its own generation. WGL and ANGLE share the conservative unknown-device bucket until the backend can provide a stable common adapter identity. Explicit device identities, owner limits, the process limit, and runtime updates are supported independently.

The budget measures estimated owned storage. CPU snapshot charges use the bitmap stride and height. The GL allocation owns RGBA8 texture storage, and the ledger accounts for its color bytes. The device driver, other Ganesh resources, and display swapchains maintain separate allocations. The probe reports no dedicated or shared residency measurement.

GPU realizations are borrowed by the active frame. Snapshot hits can reuse existing textures when retained composition is enabled. RGB conversion staging is charged only while the texture upload borrows its pixel storage. Admission failure keeps the ordinary CPU image or direct drawable path. Missing GL procedures also select those paths. Software and the default renderer policy are unchanged.

Retirement submits all relevant Skia work, queues a GL sync and polls without blocking the window thread. The texture and its charge stay live until completion, explicit deletion, and successful accounting. An unsuccessful poll or uncertain owner teardown keeps the generation charged. A closed owner cannot start a reserved allocation. Teardown must wait for an allocation which already started. Reducing limits can evict images and decline replacements while older generations retire.

## Qualification

The functional source was `828a45df85974776ccb7af5456595f93569944a6`. The Release PerformanceLab build passed with zero warnings and errors. The 26 focused tests passed, including device buckets, owner and process competition, an allocation versus teardown race, pressure-driven raster fallback, visual revisions, and retained backing damage.

The same live GL ownership code passed offscreen on WGL and ANGLE using the NVIDIA GeForce RTX 5090, driver 621.47, SkiaSharp 4.158.1, and .NET 10.0.16. Each run drew an uploaded BGRA image into explicitly owned RGBA storage and confirmed a crimson upper pixel and a blue lower pixel. The second image lookup reused the native texture. Pending retirement held 131,072 estimated GPU bytes across the upload and color backing. A peer owner was denied until the fences were observed. Both runs ended with zero charged bytes. WGL needed one nonblocking poll and ANGLE needed two.

Run the fixture with `--gpu-retirement-probe wgl --output <new file>` or the corresponding `angle` option. ANGLE needs its approved native dependency directory. The owner archive entry is `S02-g1-live-composition-resource-ownership/828a45d-20261211`, with SHA-256 manifest `32caec179ba5937cf9889ea60daede814e4a4c1e94f527bfcc17f809cef4cdb9`.

Visible multiwindow, resize, DPI, loss and presentation checks remain required for this combined candidate. A controlled comparison against legacy and adaptive-only composition, including total native transfers and actual GPU residency, is still open. Android EGL, D3D12 and Vulkan require their own ownership and presentation witnesses before using this path.

The follow-up source `2ee8902e868bf59db02c2d9befe0fd0fd4df6bc8` adds adaptive CPU pressure, bounded idle-owner polling, explicit fallback after quarantine, and the standalone ANGLE HWND liveness guard. The CPU policy samples the latest runtime memory-load observation at coarse intervals. A backend can update GPU pressure independently. Real adapter budget signals have yet to be connected. The idle sweep uses the existing cleanup drawable, skips an active frame lease, and retains charges on timeout through confirmed teardown.

The exact follow-up passed 27 focused tests and a warning-free Release build. Each backend matched all 16,384 RGBA pixels against the old Ganesh backing, including antialiased clipping and a translucent overlay, and returned all 131,072 pending owned GPU bytes. The offscreen result verifies raw ownership, blending and clipping. Dispatcher idle polling with another visible window and real device loss remain separate cases. The owner archive entry is `S02-g1-live-composition-resource-ownership/2ee8902-20261211`, with SHA-256 manifest `bbaccd87a993dab6dd73f234d93bbe9d9eb5ec600a827b00a2b6c09fd7ea36e5`.
