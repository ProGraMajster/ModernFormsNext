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
