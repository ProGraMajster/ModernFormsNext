# Native direct-label pixel qualification

This Windows probe uses an exact stock Form at 96 DPI with opaque, clipped, and overlapping stock Labels. It changes the experiment switch within an existing window. The same renderer paints four states: the legacy and direct paths before and after a label moves. Completed native paint receipts confirm the requested renderer, frame source, and expected bitmap work.

The probe waits for DWM and captures an owned 320 × 172 client crop through GDI. It checks marker colors and visible text ink, then compares every byte in each legacy/direct pair. It reports composed desktop pixels and frame receipts. Performance and physical scanout timing require separate measurements.

## Run

Build from a clean checkout of the candidate. Keep the desktop available at its current 96 DPI and use a fresh output directory for each backend. The probe opens one window at a time and closes after the four phases or a 15-second attempt budget.

~~~powershell
$fixture = './scripts/tests/fixtures/GpuQualification/DirectFormLabels'
$sha = git rev-parse HEAD
$out = "./artifacts/direct-labels/$sha"
dotnet build "$fixture/DirectFormLabelsQualification.csproj" -c Release -m:1 /p:UseSharedCompilation=false --artifacts-path "$out/build"
$dll = "$out/build/bin/DirectFormLabelsQualification/release/DirectFormLabelsQualification.dll"
dotnet $dll wgl --output "$out/wgl" --source-commit $sha
dotnet $dll angle --output "$out/angle" --source-commit $sha
~~~

The build includes the pinned desktop ANGLE asset. The tool verifies the framework assembly's source revision before it opens a window. Keep the JSON receipt and the four top-down BGR24 crops together in the owner evidence store.

On the mixed-form candidate, append `--mixed` to each invocation and use a separate results directory. This adds an opaque stock Panel alongside the three original Labels and retains the exact crop comparison. The mixed phase requires the three text labels to rasterize, the panel to draw directly, and the client bitmap to be skipped. The default invocation retains its original all-direct glyph assertions for reproducing the first candidate.
