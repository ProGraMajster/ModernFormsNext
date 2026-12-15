# S02-g1 offscreen text quality corpus

The corpus extends the [#663 glyph and quality investigation](https://github.com/ProGraMajster/ModernFormsNext/pull/663). It compares the existing framework text layout painted into a raster snapshot with the same layout painted directly into a target. The current native raster fallback and the existing byte-exact assertions remain the release gates. The limits proposed here are for review.

## Workloads and evidence

PerformanceLab ran from `a3c6f3d85cdf8530160f351908f8e0419002d7fc` in Release on Windows build 26300, .NET 10.0.15, SkiaSharp 4.158.1 and RichTextKit 0.6.175. Ganesh WGL and ANGLE/D3D11 used the RTX 5090 with NVIDIA driver 621.47. The approved ANGLE package was 2.1.27548.20260419. Each backend ran in three fresh processes. Each process measured 19 specimens at 96, 120, 144 and 216 DPI, then repeated each pair at the same origin. The DPI levels use the framework device-unit conversion. There was no visible window, native presentation, physical DPI transition or performance measurement. [Reproduction commands](../../../samples/ModernFormsNext.PerformanceLab/README.md#offscreen-text-quality-corpus)

The specimens cover 9–24 logical-pixel sizes, light, dark and disabled text, selection, underline and strikeout, wrapping, ellipsis, a partial glyph clip, fractional placement, translucent composition, and matched sRGB and linear profiles. The shaping runs used these installed faces.

| Workload | Resolved run faces |
| --- | --- |
| Latin, accents, ligature and combining mark | Segoe UI, Times New Roman and Consolas |
| Arabic, Hebrew and mixed left-to-right text | Arial |
| Devanagari | Nirmala UI |
| Japanese, Chinese and Korean sample requested in Segoe UI | Yu Gothic UI, Segoe UI and Malgun Gothic |
| Emoji sequence and Latin text | Segoe UI and Segoe UI Emoji |

The layout fingerprint includes measured extents, line ranges and baselines, run direction, measured advances, resolved face attributes, glyph IDs, clusters, positions and computed RichTextKit caret rectangles. All 76 cells matched between raster and direct paths and across the three backends, with zero missing glyph IDs. Initial and repeated pixels matched within each process on both paths. The respective raster and direct hashes were stable across the three fresh processes of each backend. WGL and ANGLE returned identical raster and direct hashes in all 76 matched cells on this adapter. Interactive caret movement, focus, UI Automation and accessibility require their own checks through real controls.

## Protected pixels and diagnostic results

The raster path independently renders a reference coverage image. Only pixels with alpha strictly between 0 and 255 inside the text clip are edge candidates. Background, opaque interiors and pixels beyond the clip retain exact equality. The comparator checks these categories with known interior and outside-clip changes before running the corpus. Selection, decorations, emoji, stress clips, fractional placement, translucent composition and alternate profile specimens require exact comparison over the entire image. Their differences count as protected even when a coverage mask overlaps them.

| Backend | Exact cells | Changes confined to eligible glyph edges | Cells with protected differences | Cells with differences outside the clip |
| --- | ---: | ---: | ---: | ---: |
| Software | 4 | 38 | 34 | 0 |
| WGL | 0 | 38 | 38 | 0 |
| ANGLE/D3D11 | 0 | 38 | 38 | 0 |

The Arabic case at 144 DPI changed two protected pixels on each backend, at maximum delta 2. The Devanagari case at 144 DPI changed four protected pixels on Software and two on each GL route, at maximum delta 1. Those cells retain fallback. Fractional placement reached delta 70 on all three paths. The four exact Software results were the matched linear profile. The corresponding WGL and ANGLE cells still differed. At 144 DPI the decorated WGL specimen changed 645 protected pixels with maximum delta 1. These cases demonstrate why a small channel delta gives insufficient evidence on its own.

## Proposed limits for the observed profiles

For review on the 38 shared-eligible cells, preserve all protected-pixel and shape checks before applying the table below. P95 takes the maximum absolute channel delta per edge pixel, including unchanged edges. Maximum takes the largest such channel delta in the cell. The proposed initial limits are the observed limits for these exact corpus profiles on the tested WGL and ANGLE device.

| Eligible profile and measured DPI | Edge P95 limit | Maximum edge channel delta | Largest observed share of reference edges changed |
| --- | ---: | ---: | ---: |
| Segoe UI small Latin at 96, 120, 144 and 216 DPI | 1 | 1 | 66.53% |
| Segoe UI large Latin at 96, 120, 144 and 216 DPI | 1 | 1 | 59.06% |
| Segoe UI disabled text at 96, 120, 144 and 216 DPI | 1 | 1 | 89.08% |
| Segoe UI wrapped text at 96, 120, 144 and 216 DPI | 1 | 1 | 70.45% |
| Arabic in Arial at 96, 120 and 216 DPI | 1 | 2 | 64.91% |
| Devanagari in Nirmala UI at 96, 120 and 216 DPI | 1 | 2 | 69.49% |
| Consolas on the dark backdrop at 96, 120, 144 and 216 DPI | 2 | 2 | 100% |
| Hebrew in Arial at 96, 120, 144 and 216 DPI | 2 | 2 | 91.18% |
| CJK fallback at 96, 120, 144 and 216 DPI | 2 | 2 | 92.73% |
| Times New Roman on the light backdrop at 96, 120, 144 and 216 DPI | 2 | 4 | 94.44% |

Use the changed-edge fraction for diagnostics. A high fraction can accompany small magnitudes, as in Consolas. Owner review, normal-size visible comparison, Intel or another adapter, and repetition under additional display and font configurations remain necessary before using a numerical policy in a backend. Android EGL/GLES, Direct3D 12, Ganesh Vulkan and Graphite Vulkan have no corresponding run in this corpus.

The owner archive is `2.0.0/S02-g1-text-quality-contract/a3c6f3d85cdf8530160f351908f8e0419002d7fc`. Its 195 verified entries include the nine raw reports, source and binary identifiers, Windows font file hashes, raw RGBA samples and reference masks, the reduction script, and `text-quality-comparison.png`. The SHA-256 digest of `SHA256SUMS` is `3de9a6a0c6c8976a888bb57e615e946470454f1951f21ac47ce70f10f4d78e5f`.
