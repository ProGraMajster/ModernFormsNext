# Bounded immutable snapshots on the WindowBase composition path

This is the first WindowBase implementation of strategy A under [#650](https://github.com/ProGraMajster/ModernFormsNext/issues/650). It complements the offscreen prototypes from [#649](https://github.com/ProGraMajster/ModernFormsNext/pull/649). It retains complete, immutable CPU images for the opt-in hardware final composition pass. Per-window ownership is limited to eight images and an estimated 8 MiB of raster pixels. The cache matches the bitmap-write revision, which advances even when a descendant changes pixels in an otherwise unchanged ancestor. Small destination clips use the existing bounded bitmap subset. Transformed layers and Software keep their existing paint paths. The cache releases unseen layers and is cleared on a backing change, DPI transition, hide, close, or Software fallback. These are cache-accounted CPU bytes. Native command and backend references may survive eviction.

## Functional checks

Targeted Windows .NET 10 tests passed 145/145. They cover reentrant invalidation from either paint callback, partial descendant updates, old/new geometry damage, recovery after a failed ancestor paint, and preservation of old recorded pixels after source mutation and snapshot eviction. The PerformanceLab Release build finished with zero warnings and errors. The experiment is disabled by default.

## Controlled real-Form diagnostic

Each row contains three matched pairs in fresh processes from source commit 9c1a80f3f56a58fd9cbe61017aa55cff23f0b10b. The order alternated. Each trial started after two ambient CPU samples at or below 20%. The Windows 11 build 26300 host used an i9-14900K, RTX 5090 with driver 32.0.16.2147, balanced power plan, 1920 × 1080 at 144 Hz, 96 window DPI, .NET 10.0.16, and SkiaSharp 4.158.1.

The static workload repeatedly invalidated a real Form after laying out 80 stock labels. It retained 96 measured native paint callbacks per trial. The changing CollectionView workload retained 120 callbacks over the versioned 100,000-item workload. Both variants verified the requested renderer in their receipts.

| Backend and workload | Median process CPU, legacy → snapshots (ms) | Paired CPU differences (ms), snapshots − legacy | Median callback p99, legacy → snapshots (ms) | Median end private memory, legacy → snapshots (MiB) |
| --- | ---: | --- | ---: | ---: |
| WGL, static Form | 406.25 → 250.00 | +125.00, −187.50, −203.12 | 46.28 → 37.76 | 122.47 → 111.45 |
| WGL, changing CollectionView | 1078.12 → 1218.75 | 0.00, +203.12, +93.75 | 44.02 → 40.09 | 145.99 → 150.25 |
| ANGLE/D3D11, static Form | 296.88 → 250.00 | −109.38, +140.62, −46.88 | 34.28 → 45.81 | 111.79 → 108.39 |
| ANGLE/D3D11, changing CollectionView | 953.12 → 1046.88 | −93.75, −265.62, +140.62 | 39.33 → 37.02 | 133.12 → 139.85 |

In all six static snapshot runs, two snapshots were created and reused 208 times over the full capture, including warmup. The scrolling runs created 134 snapshots, reused 134, and released 132. Only two images were still held at collection, totaling 2,588,160 accounted bytes. The paired CPU direction varies, and the WGL scrolling pairs show neutral or increased process CPU. Reuse depends on whether the flattened pixels stay stable. These trials support a separate admission policy experiment for frequently changing layers.

Callback intervals measure native paint callbacks. GPU time, GPU memory, actual uploads, display presentation intervals and physical input latency were unavailable. Headless pixel checks establish correctness for the tested canvas conditions. Hardware readback and independent cross-backend parity remain qualification work. Stable v1.12.1 continues to be the release reference, with its own consumer workloads and environment record.

## Evidence

Owner archive: 2.0.0/S02-g1-window-composition-snapshots/20261210-164139. The paired summary, raw JSON, logs and environment receipts are covered by SHA256SUMS. Verified files: 90. Manifest SHA-256: 0fa8d67fc2c3ae12662d54bd16495ffa64db73c19d322d424b8b3f234d8da121.

The initial batch included eleven ANGLE startup failures with its optional native asset missing. It also produced one extra successful ANGLE trial when the approved asset was staged. The controlled ANGLE pairs are all from the dedicated repeat batch, which used the same managed build and the pinned native SHA-256 53191a77fe783cd757ca7767077c2a64a662e7043777a5b4ab74980d4a0b73e3. The archive retains all of these attempts.
