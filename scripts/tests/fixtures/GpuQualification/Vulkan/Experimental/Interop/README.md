# Ganesh Vulkan source patches

These source-only patches extend the qualified Ganesh/D3D12 pair:

- Native base for this series `ed0e77d69fa1feb2672f5776085f4e7f2f37d1a4`.
- Managed base for this series `2902fc0708df6ea9fa88e4d735233f6229caf6dd`.
- Resulting local native revision `9528003892307e6234e05b8c38ba99dc0e7bb39d`.
- Resulting local managed revision `cfa4c32a895edc253a6c5864a9fefcfc79b40934`.

Apply patches 0004 and 0005 to the exact native base in that order. Apply 0006 to
the exact managed base. Use `git apply --unidiff-zero --check` before applying.
Update the managed `externals/skia` gitlink to the resulting native commit. The
previous [Ganesh/D3D12 source-only series](../../../Direct3D12/Presentation/README.md)
contains the common flush and checked submit plus the independent D3D12
descriptor-heap correction.

Patch 0004 exposes the fixed-width WSI handoff. Patch 0005 makes the submission
wait scope include the initial image layout transition only for the new acquire
operation. Ordinary Ganesh waits retain their prior scope. Patch 0006 exposes
the handoff on the local managed line. The official package graph consumes
none of these patches. Preserve original paired assets and their evidence
before rebuilding native scratch outputs incrementally.

[Vulkan WSI qualification](../../../../../../../docs/development/2.0.0/MODERNFORMSNEXT-2.0.0-GANESH-VULKAN-PRESENTATION.md)
