# First-use glyph diagnostic

Build the fixture separately for each pinned SkiaSharp managed/native pair.
Pass the absolute managed and Windows x64 native paths as `SkiaManaged` and
`SkiaNative`. Use a separate intermediate directory for each build. Start a
fresh process for each trial and supply a new JSON path. The probe checks the
loaded native path and records both DLL hashes after the measured intervals.

The complete timed interval starts before the first raster surface and includes
software setup, the default font manager, matching Segoe UI Emoji, creation of
the current title's text blob, drawing and flushing. A second pass runs in the
same process. Pixel readback happens after each timed interval and checks that
the work produced ink. No setup step prewarms the font path.

Seven interleaved, fresh-process trials per pair on Windows x64 and .NET 10.0.15
matched the same raster pixel digest in all first-use and repeated draws.

| First-use median, ms | 3.119.2 | 4.158.0 | 4.158.1 |
| --- | ---: | ---: | ---: |
| Default font manager | 0.013 | 1.492 | 1.574 |
| Typeface matching and font creation | 2.173 | 1.918 | 1.872 |
| Text blob build | 1.734 | 13.366 | 13.023 |
| Draw and flush | 0.454 | 0.822 | 0.820 |
| Complete interval including raster setup | 15.691 | 24.593 | 24.368 |
| Repeated complete interval | 0.066 | 0.083 | 0.087 |

The earlier scoped ETW trace identified DirectWrite in the first-paint stack.
The isolated comparison reproduces the first-use cost without RichTextKit or
HarfBuzz. Its timing phases do not attribute every millisecond to DirectWrite
or a specific cache. Keep the 21 trials under competing load as diagnostics.
Repeat the controlled probe, scoped native attribution and framework first
paint for the exact release candidate. [Earlier Windows evidence](https://github.com/ProGraMajster/ModernFormsNext/blob/15d052cb8054640eac18c7766f094f14157ed90a/docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-S02-C-REPORT.md#ukierunkowana-diagnostyka-windows)

The owner-store directory is
`2.0.0/S02-c-first-glyph-561/ffb0267f7dcaeb4532d7759e45de877aa090040f/20261209`.
Its 91-file manifest SHA-256 is `72a872f068ab7c6ad04535636a291b02c4be62a2b391d321244d29932f03045b`.
