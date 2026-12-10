# Experimental direct Form label composition

This [#653](https://github.com/ProGraMajster/ModernFormsNext/issues/653) pilot draws an eligible Form's labels into its active Skia frame. It reuses the stock background and Label paint hooks, preserves normal child order and clipping, and avoids allocating the flattened client bitmap or individual label bitmaps. Managed chrome uses its existing path. The app switch ModernFormsNext.Experimental.DirectFormLabels is off by default.

Admission is limited to exact stock Forms with only opaque rectangular stock labels in the visible client, a stock LabelRenderer, integer 96 DPI, and a compatible RGBA or BGRA canvas. Custom renderers and derivatives, images, brushes, nontrivial borders and clipping, transforms, shadows, interaction effects, and other scale factors use the existing composition path. A later ineligible frame can regenerate its legacy bitmaps.

## Functional results

131 focused tests passed. The eight direct-composition cases in that run covered headless pixel parity, overlap, managed chrome, clipping, movement and hiding, and fallback for ineligible clients. The native fixture builds with zero warnings and errors.

On source commit dad7d3c, WGL and ANGLE/D3D11 on an RTX 5090 each completed four real native paint phases. The three direct labels reported zero bitmap repaints and three composited controls in both direct phases. Each legacy phase reported four bitmap repaints including the client area. All phases passed the old/new location, clipping, text ink, and active renderer checks.

| Comparison, on each backend | Differing pixels out of 55,040 | Maximum absolute difference in an 8-bit channel |
| --- | ---: | ---: |
| Original position, legacy versus direct | 540 | 2 |
| Relocated position, legacy versus direct | 533 | 1 |

The difference is concentrated in pixels around antialiased glyphs. Both backends produced the same bytes for their corresponding phases. The exact-pixel gate failed, and this result carries no performance qualification or production approval. The test retains the current pixel requirement. The next comparison needs to establish the cause of the glyph blend difference and qualify any renderer change against the raster reference.

## Evidence

- Native pixel comparison, exact production source and fixed receipt selection: 2.0.0/S02-g1-direct-form-labels/20261210-165813, 14 files, SHA256SUMS digest a0fbe3904986b4533e014256f4bd89b69d08d62b6c7715b67fad1dcf502755ca.
- Initial native fixture attempt: 2.0.0/S02-g1-direct-form-labels/20261210-165650, five files, SHA256SUMS digest 72fe7a4235f33f5005173ce1d053a6d9311c88c4efa22698bd81f207fc0b74c4. The verifier expected the wrong profiler boundary and stopped before collecting crops. The corrected verifier checks NativePaint receipts.

Reproduction: [native fixture](../../../scripts/tests/fixtures/GpuQualification/DirectFormLabels/README.md).
