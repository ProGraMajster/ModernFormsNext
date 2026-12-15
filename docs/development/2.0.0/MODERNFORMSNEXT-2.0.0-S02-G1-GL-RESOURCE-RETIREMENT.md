# Render resource budget and native GL retirement

The [#652](https://github.com/ProGraMajster/ModernFormsNext/issues/652) prototype introduces the internal WindowKit reservation ledger used by the PerformanceLab native qualification. It can account for CPU and GPU bytes independently, per owner and across the process. Recreated device generations share their owner's cap. Configuration can lower limits under pressure while outstanding charges remain applied. Cancel a reservation when an allocation produces no resource. After a successful allocation, release CPU ownership explicitly, or keep GPU ownership charged through the backend's completion or confirmed teardown.

An unusable GPU generation enters quarantine and stops admitting resources. When native teardown is confirmed, its GPU charges can be returned. Independently owned CPU images retain their charges through that teardown. The prototype exposes no new public API or default policy.

## Native qualification

The hidden WGL and ANGLE cases allocated an RGBA CPU bitmap, its immutable snapshot, a real Ganesh texture, and an offscreen GPU surface. The two CPU buffers accounted for 2,097,152 bytes. The texture and target accounted for 1,310,720 GPU bytes before retirement. Both a new generation of the original owner and an independent owner were denied extra GPU admission before the texture's completion was observed. After the texture was retired the target remained charged for 262,144 bytes. Both tests read back the Crimson marker and ended with zero recorded charges.

The fence is inserted after Ganesh flush and nonblocking submit on the owning context. The first client poll publishes the fence with the GL sync flush flag. Every poll uses a zero timeout. The earlier WGL case passed and ANGLE timed out on the target fence with standalone glFlush and a zero-flag poll. The revised strategy passed both backends. On the final source 93b5661f645b50c3d9373061aa832f61d5e120e2, WGL used two texture polls and one target poll. ANGLE used two texture polls and three target polls. [Khronos client wait contract](https://wikis.khronos.org/opengl/GLAPI/glClientWaitSync) · [ANGLE D3D11 query path](https://chromium.googlesource.com/angle/angle/%2B/a2ec134468a55e02b1d8c81b70f975b3e1d4b9d1/src/libANGLE/renderer/d3d/d3d11/Fence11.cpp)

46 focused tests passed, including concurrent admission, changed limits, a quarantined generation, preservation of separately owned CPU pixels through GPU teardown, and a pending GPU allocation across generations. The native samples are resource-ownership evidence on RTX 5090. The ledger reports owned allocation estimates. GPU cache, driver scratch and physical residency require separate accounting.

## Admission by extent

Illustrative RGBA8 charges before alignment, depth, extra samples, layers, staging, or driver allocation.

| Device extent | One image estimate | Fits an illustrative 16 MiB per-window limit |
| --- | ---: | --- |
| 1920 × 1080 | 7.91 MiB | Yes |
| 2560 × 1440 | 14.06 MiB | Yes |
| 1920 × 1080 logical at 150% | 17.80 MiB | No |
| 3840 × 2160 | 31.64 MiB | No |
| 5120 × 2880 | 56.25 MiB | No |
| 7680 × 4320 | 126.56 MiB | No |

Real policy should use actual device-pixel dimensions, count outstanding generations and concurrent windows, and limit admissions using process and hardware pressure. The earlier 16 MiB per-window and 48 MiB process values remain experimental. The probe uses its own small limits to exercise denied admission with real resources. Integrate with native queues only after proving timely completion, loss quarantine and checked teardown. Continue with the existing fence, acquired-image and recording retirement contracts for D3D12, Vulkan and Graphite. [Ownership study](MODERNFORMSNEXT-2.0.0-S02-G1-RESOURCE-OWNERSHIP.md)

## Evidence

- Final source and both GL receipts: `2.0.0/S02-g1-resource-ownership/20261210-181028-real-gl`, five files, SHA256SUMS digest `372b2ef336b5ea92eb34c14f789b3c1652b59636ceea784d8da8861900bdcba8`.
- First passing flush-flag proof: `2.0.0/S02-g1-resource-ownership/20261210-180816-real-gl`, five files, digest `19430b2df77b92c7256325f12f64777f61e8e728468be12e2a276baecf04a720`.
- Initial ANGLE timeout: `2.0.0/S02-g1-resource-ownership/20261210-180542-real-gl`, five files, digest `758900c2a1c8f760f201f527b9ea4acc4bb3e2afe878a0a35703d5d797a51c7e`.
