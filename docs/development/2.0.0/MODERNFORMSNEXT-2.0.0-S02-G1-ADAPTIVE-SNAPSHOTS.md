# Adaptive admission for bounded Form snapshots

This experiment extends [#650](https://github.com/ProGraMajster/ModernFormsNext/issues/650) in [#656](https://github.com/ProGraMajster/ModernFormsNext/pull/656). [#658](https://github.com/ProGraMajster/ModernFormsNext/pull/658) contains the production visual revision foundation as a separate review. The adaptive path is available through PerformanceLab and is disabled by default.

## Admission

Observe a clean, complete layer on three consecutive eligible frames before copying its pixels. A layer that would consume over half the byte budget needs four frames. Device-pixel stride and size determine the charge. When an admitted image is replaced before two cache hits, the same owner needs six stable frames for readmission. A successful interval with two cache hits restores normal admission after the next change. The earlier opt-in eager policy remains available as a comparison.

The cache bounds candidates as well as images, releases unvisited entries, and observes both the per-window count and byte limits. The existing clipped bitmap subset path continues to handle narrow clips. Visibility, target changes, DPI and disposal still retire the cache. Record created images, reused images, estimated copied CPU bytes, time spent in image creation, and denied or deferred admissions. Use the actual buffer-write revision so a changed descendant invalidates the flattened ancestor image.

## Functional verification

61 focused tests passed. The new cases cover a repeatedly changing layer next to a stable layer, a tighter admission period after an early retirement, and a larger layer. The same candidate completed ten real-window runs. Host CPU samples were 59–100% in the recorded series. The following table compares observed work counters.

| Scene | Policy | Images created | Image reuses | Estimated CPU snapshot bytes |
| --- | --- | ---: | ---: | ---: |
| Static, WGL and ANGLE per run | Eager | 2 | 208 | 2,588,160 |
| Static, WGL and ANGLE per run | Adaptive | 2 | 204 | 2,588,160 |
| Changing 100,000-item CollectionView, WGL | Eager | 134 | 134 | 326,991,360 |
| Changing 100,000-item CollectionView, WGL and ANGLE per run | Adaptive | 1 | 131 | 130,560 |

The stable Form chrome remained the admitted layer during changing CollectionView trials. Each trial retained the requested hardware backend and the expected 96 or 120 native paint samples. CPU time and actual texture-transfer comparisons remain open. The byte counts describe the opt-in CPU snapshot copies. The legacy canvas can still copy bitmap subsets or send changed pixels through its own upload path.

## Evidence

Exact implementation 5823911c09db0e07e0547ced56c4d07fabcdf47f. The owner archive uses `2.0.0/S02-g1-adaptive-snapshots/20261210-175652` (29 files, SHA256SUMS digest `d951c9ef4efb69b387b47a59fc5b52b246c2bb4c6a16fd747ccd040b2e511339`) and `2.0.0/S02-g1-adaptive-snapshots/20261210-175915` (four files, digest `be27538ad6df5eb59e37253aefc175a634b0bc5a2a4cd638a121760c3671be23`).
