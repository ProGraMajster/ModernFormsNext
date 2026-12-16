# Physical touch release qualification

Build the Android fixture from the same commit as the candidate and record the
APK digest. Install and launch the fixture on the physical test station, then
drag several times with a single finger while the viewport is away from its
range endpoints. Use the log tag `MfnPhysicalTouch` to capture gesture
outcomes. The fixture records touchscreen events exposed by Android through
the normal window dispatch. It has no event injection path.

An `Up` row with `exercised=true` has movement during the drag, a changed
terminal coordinate and room in the direction of that coordinate. That row
needs `passed=true`. A row with `exercised=false` establishes the physical
gesture path but leaves the final-delta case open. Record a platform
`Cancel` separately. The earlier synthetic MotionEvent tests and the Windows
digitizer case remain separate evidence.
