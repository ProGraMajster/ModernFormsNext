# Physical touch release qualification

Build the Android fixture from the same commit as the candidate and record the
APK digest. Install and launch the fixture on the physical test station, then
drag several times with a single finger while the viewport is away from its
range endpoints. Use the log tag `MfnPhysicalTouch` to capture gesture
outcomes. The fixture records touchscreen events exposed by Android through
the normal window dispatch. It has no event injection path.

An `Up` row with `exercised=true` has movement during the drag, a changed
terminal coordinate and room in the direction of that coordinate. That row
needs `outcome=passed`. A row with `exercised=false` establishes the physical
gesture path but leaves the final-delta case open. Record a platform
`Cancel` separately. The earlier synthetic MotionEvent tests and the Windows
digitizer case remain separate evidence.

On the NX769J, the owner operated the fixture built from `3dd68ec`. It recorded
63 physical releases and 62 gestures with movement. All releases matched the
last Move coordinate, so this run confirms physical bidirectional scrolling
and leaves the changed terminal coordinate to separate evidence. Owner receipt
`S04-touch-release-final-delta/20261216-physical-nx769j`, manifest SHA-256
`a60a2df6ad258097ffdc74241d94d619b4654bda4f02a790279cc3f1b0806405`.
