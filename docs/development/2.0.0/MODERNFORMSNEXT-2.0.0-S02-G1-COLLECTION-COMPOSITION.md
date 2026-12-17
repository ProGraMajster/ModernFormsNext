# Mixed composition for a virtualized CollectionView

This Draft extends [#655](https://github.com/ProGraMajster/ModernFormsNext/pull/655) and contributes to [#653](https://github.com/ProGraMajster/ModernFormsNext/issues/653). The existing `ModernFormsNext.Experimental.DirectFormLabels` switch remains off by default. Software remains the default renderer.

## Layer ownership

An eligible stock CollectionView draws its viewport background directly on the existing Form canvas. Its realized default rows and stock scrollbars retain their existing raster backbuffers and go through the ordinary `PaintChildren` order, clipping, and composition. The additional CollectionView and transparent Form-client backbuffers are bypassed. The canonical item generator still owns realization and recycling, including its original item identity, selection, and accessibility behavior.

The Form adapter verifies the canonical private client layer before applying the experiment. Derived Forms can participate when their existing paint hooks leave a compatible canvas. A stock opaque Panel with a qualified subtree may draw directly. When a trusted descendant needs blending or transform isolation, that panel keeps its existing complete backing and can coexist with the direct CollectionView. Custom painters, templates, native children, unqualified effects and incompatible composition groups keep the existing Form route. This first slice admits eligible 96 DPI, untagged RGBA/BGRA frames and opaque rectangular boundaries.

The selection is frame-local. Realized rows keep their existing content and raster state across paints, including the normal position-only fast path. The slice adds no work proportional to the 100,000-item source size. Cross-frame GPU resource ownership and retained target damage stay under #650–#652. Direct graphics text keeps the raster fallback until a separate text-quality decision. [Text quality proposal](MODERNFORMSNEXT-2.0.0-TEXT-QUALITY-CONTRACT-PROPOSAL.md)

## Headless comparison

Two matched real Form scenarios each used 100,000 items and captured six deterministic scroll positions. One uses changing row text. The other assigns the same visual text to every logical item and still uses the stock generator's real clear, prepare and attach hooks. Both contained an overlapping opaque Panel with a translucent child, preserving its original isolated raster output. The derived Form also painted a sentinel through its existing hook.

| Scenario | Exact pixel pairs | Bitmap repaints, legacy to mixed | Compositions, legacy to mixed | Final realized and recycled |
| --- | ---: | ---: | ---: | ---: |
| Changing text | 6/6 | 42 to 30 | 78 to 72 | 12 and 13 |
| Constant text | 6/6 | 42 to 30 | 78 to 72 | 12 and 13 |

Final selection and viewport range matched. Counts describe the six captures in each Headless scenario. They do not measure texture transfer, CPU/GPU timing, memory, or native presentation. The experiment keeps the stable and changing inputs independently identifiable in PerformanceLab using the existing real collection workloads.

On implementation commit `f9262dc42f5c9582faf722fc67fbdb1fc5d4562d`, 51 targeted Headless tests and 51 core tests passed. PerformanceLab built without warnings or errors. The owner evidence is `2.0.0/S02-g1-collection-composition/f9262dc42f5c9582faf722fc67fbdb1fc5d4562d`. Its `SHA256SUMS` covers three files and hashes to `e2efcda5bf3ce4e974ff48679c0b29d9363021e778be4fa551ff396a98ef41fc`.

## Native qualification

Use PerformanceLab's paired `--mixed-composition enabled` and `--mixed-composition disabled` runs on the same binaries and environment. The mixed experiment is applicable to the exact stock collection in the changing and constant workloads. The retained-visual diagnostic uses a custom CollectionView subclass and continues through the legacy painter. Verify active renderer, stable and changing content, raster-owner counts, pixels, clipping, recycling and isolation before controlled timing.

A native series on WGL and ANGLE should measure CPU work, actual GL payload, process RAM/GPU memory and frame times separately. Keep the requested display, workload, commit, DPI, backend and adapter matched. Android EGL/GLES, Direct3D 12 and Vulkan need their own retained-target and presentation qualification. [PerformanceLab instructions](../../../samples/ModernFormsNext.PerformanceLab/README.md#mixed-collection-composition)
