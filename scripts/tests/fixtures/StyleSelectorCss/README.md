# CSS selector compilation probe

This Windows development fixture compiles a small stylesheet into the existing immutable
`StyleRuleSet`. A fixed type catalog maps names to registered controls. The probe supports type
selectors, `*`, class conjunctions, `color` and `background-color` with six-digit RGB values.
The framework's property precedence, rule ordering and class invalidation are exercised through
ordinary controls. The probe also verifies that a class change preserves a disabled button's
active style and that returning to normal uses the latest selector value. The supported
`:focus`, `:disabled`, `:hover` and `:pressed` selectors use resolved framework states.
A conjunction of enabled states uses the highest-priority state and checks the other
conditions against live interaction state. Each pseudostate adds one class to specificity.
Explicit state and local values and the DynamicResource contract retain their priority.

An active state selector rematch settles an interrupted animation through the existing
visual-state cancellation path. Inactive rematches preserve the normal style. Pressed
rules apply to controls that already participate in activation visuals. Pressed styles
continue to inherit the hover style through the existing style chain.

```powershell
dotnet run -c Release --project scripts/tests/fixtures/StyleSelectorCss
```

The fixture checks supported and rejected stylesheet inputs before measuring 200 separate
compilations of a 320-rule stylesheet after ten warmup compilations. The JSON result reports
parse and rule construction time and managed allocation per sheet. Attachment, repaints,
presentation and steady-state matching have separate costs.

On source `94cdb57` at the Windows development station, five independent Release processes measured a median of
0.239 ms per sheet, with a range of 0.235–0.244 ms and 128,056 managed bytes per sheet in each
process. Owner evidence `S03-css-selector-probe/20261215-first-comparison`. Manifest SHA-256
`34ed13e70771869b9679aefedd0caa0e120d37eb33cddb478cfd0087876e1068`.
