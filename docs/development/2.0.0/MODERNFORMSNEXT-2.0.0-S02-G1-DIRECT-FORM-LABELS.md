# Experimental direct Form label composition

This [#653](https://github.com/ProGraMajster/ModernFormsNext/issues/653) pilot draws an eligible Form's labels into its active Skia frame. It reuses the stock background and Label paint hooks, preserves normal child order and clipping, and avoids allocating the flattened client bitmap or individual label bitmaps. Managed chrome uses its existing path. The app switch ModernFormsNext.Experimental.DirectFormLabels is off by default.

The first candidate admitted exact stock Forms with only opaque rectangular stock labels in the visible client, a stock LabelRenderer, integer 96 DPI, and a compatible RGBA or BGRA canvas. A later ineligible frame could regenerate its legacy bitmaps. The sections below preserve that candidate's native findings and describe the mixed-form follow-up.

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

## Offscreen glyph investigation

The PerformanceLab glyph probe compares the existing framework text renderer on an opaque CPU backing followed by a bitmap draw, and the same renderer drawing into the destination. It compares all four channels of each pixel after reading both targets in the same format and profile. WGL and ANGLE use hidden offscreen Ganesh targets without presentation. Integer positioning, font, layout bounds, text, foreground, and background match between paths. Each factor changes one property unless the case explicitly matches both profiles or combines sampling and placement.

| Integer framework text case | Software | WGL | ANGLE |
| --- | ---: | ---: | ---: |
| BGRA raster source and opaque RGBA target | 331 / 1 | 363 / 1 | 364 / 1 |
| BGRA raster source and opaque BGRA target | 0 / 0 | 363 / 1 | 364 / 1 |
| Premultiplied RGBA target | 331 / 1 | 363 / 1 | 364 / 1 |
| Matched linear color profiles | 0 / 0 | 152 / 1 | 152 / 1 |
| Transparent glyph coverage on a premultiplied target | 0 / 0 | 1 / 1 | 1 / 1 |
| Aliased primitive font control | 0 / 0 | 0 / 0 | 0 / 0 |

Cells show differing pixels out of 14,104, followed by the maximum absolute difference in an 8-bit channel. Explicit sRGB metadata, integer linear versus nearest sampling, and Src versus SrcOver for the opaque bitmap draw left the native result at the same per-backend counts. A mismatched linear destination raised the maximum to 33. Fractional destination placement produced much larger differences. Grayscale antialiasing, hinting and subpixel-positioning changes redistributed low-bit differences and did not establish exact parity for the stock renderer. The bright-ink comparison is diagnostic only. It never substitutes for the exact pixel comparison.

The difference is already present in the offscreen target before a native swap or desktop copy. Coverage-only differences are much smaller than the opaque result, and changing channel layout can also introduce discrepancies entirely on Software. This identifies the color/coverage composition path as a contributor. The probe does not isolate a particular Skia shader or CPU rounding operation. Keep the existing native exact-pixel gate and font defaults. If exact direct-text parity proves impractical, review any proposed image-quality contract separately using paired glyph, clipping, color and accessibility evidence.

The three completed probe receipts have SHA-256 values `216371c3dbcaee2104e6da3aab6dc7dda7924ad8f79d0c5a3426d6cff8312383` (Software), `8a6aec7c182516ae848f37ade90b42974ae39cb010905f715b49ee821be9cb58` (WGL), and `d0b1c4b6ac223c44b6361f10b99715c7bf4dea0c8447a44f4ae1e834312e052b` (ANGLE). The first ANGLE attempt stopped because the pinned qualification native module directory was unset. The completed retry used the existing pinned module. [Probe instructions](../../../samples/ModernFormsNext.PerformanceLab/README.md#offscreen-glyph-composition-probe)

## Mixed-form follow-up

The experiment now projects an opaque stock layer selection for the current frame. The existing `PaintChildren` traversal applies its normal order, culling, callbacks and fallback. An exact opaque rectangular `Panel` can draw its own background through the stock paint hooks and compose a mixture of direct nested panels and eligible labels. Stock opaque rectangular `Button` and `PictureBox` leaves keep their own raster buffers and are composited in the same order. Text-bearing labels keep their stock raster buffers on hardware and on Software targets whose color type differs from the platform bitmap format. A glyph-only hardware scene continues through the legacy client path. Software can reuse independent opaque raster layers without an additional client bitmap.

The client flatten is bypassed only where every participating layer has a proved opaque rectangular backing. Unknown painter or renderer, custom control, scrolling Panel, NativeViewHost, incompatible scale or pixel profile, clip geometry, opacity or transform, shadow and interaction effects still use the existing flattened client composition. An isolated leaf retains its normal content, geometry and accessibility behavior. The follow-up passed 78 targeted Headless tests, including the original exact-pixel checks, nested opaque panels, overlapping raster and direct layers, image content, and fallback when a subtree becomes translucent. The simulated hardware case validates policy selection on a TestHost framebuffer. The native fixture has a separate `--mixed` case requiring byte-for-byte crop parity and the expected raster/direct counts. Physical mixed-form GPU qualification remains open.

The projection holds direct layer membership for the paint lease. It adds no extra control or accessibility hierarchy and owns no cross-frame GPU resources. As #650–#652 integrate, the same composition path can carry revision-keyed snapshot or promoted image access into eligible isolated leaf draws on the active frame canvas. The retained target selected by #651 supplies preservation and damage independently. Keep frame capabilities off nested raster bitmaps and leave ownership, budgets and retirement at their existing layer or target boundaries.
