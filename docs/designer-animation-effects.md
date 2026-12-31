# Designer animation and interaction-effect definitions

ModernFormsNext Designer edits animation configuration as detached document data. Opening a
Property Grid editor keeps the document and application assembly separate. **Animation Recipe**
offers explicit playback on a stock sample control using the framework scheduler.

## Property Grid surface

The design root and ordinary controls expose four separate concepts:

- **Interaction Effects** is an ordered collection. The editor can add built-in `RippleEffect`
  and `PressScaleEffect` entries, keep duplicates when runtime permits them, remove entries, and
  move entries up or down. The selected entry displays its supported properties as detached
  `Property=Value` fields.
- **Layout Transition** maps to the public `Control.LayoutTransition` API. It exposes `Enabled`,
  `DurationMilliseconds`, and a built-in easing identifier. Reset removes the optional value.
- **Visual State Transitions** maps directional `VisualState` pairs to the existing
  `Control.StyleTransitions` collection. Each line identifies `From`, `To`, duration, and easing.
- **Animation Recipe** composes a bounded sequence of presentation changes for controls, including
  a UserControl root. Its first line
  selects the activation event. The dialog provides Play, Stop and Restart.

The editors keep private working copies until **OK**. **Cancel** leaves the document unchanged.
There is no independent runtime animation model in Designer and these definitions never appear as
control children in Document Outline. Existing JSON-based control copy/paste deep-copies their
structured values.

## Stable `.mfdesign` representation

Interaction effects and transitions use the existing `DesignPropertyValue` structured-object shape.
Documents without animation recipes keep the same format selection.

Interaction effects are stored in `InteractionEffects` with `Count` plus ordered `ItemN` values.
Each item carries a namespace-qualified, assembly-independent runtime type name and only explicitly
changed properties. Transition collections use the same deterministic `Count`/`ItemN` convention.
`LayoutTransition` is one structured value. Default effect properties are omitted so resetting a
field does not create unnecessary generated assignments.

`TimeSpan` properties are stored as finite, non-negative milliseconds. This matches the existing
effect document convention and is displayed as `DurationMilliseconds`. The generator emits
`TimeSpan.FromMilliseconds(...)` and the reverse parser recognizes that exact supported shape.

Runtime easing values remain `Func<float, float>` delegates. `.mfdesign` never serializes a
delegate. It stores a stable identifier such as `Linear`, `EaseOut`, or `CubicOut`, which generation
maps to `ModernFormsNext.Animations.Easings.<identifier>`. An unknown identifier produces a
controlled diagnostic and is not executed or guessed.

The transition and effect editors also offer [curve presets](animations.md#parameterized-curves).
Their data uses the exact invariant token returned by `EasingCurve.Identifier`.
For example, `Power:In:4.5` generates the method group
`global::ModernFormsNext.Animations.EasingCurve.Parse("Power:In:4.5").Sample`.
Reverse import accepts a validated string literal in that shape. Variables, calls
that compute the token and custom delegates stay outside the data grammar.

## Built-in and project-owned effects

Built-in descriptors are defined once in the neutral Designing layer and are shared by the editor,
generator, and conservative reverse parser. Project effects are opt-in source metadata:

```csharp
[DesignableAnimationDefinition("Glow")]
public sealed class GlowEffect : InteractionEffect
{
    [DesignableAnimationProperty(
        DesignableAnimationPropertyKind.Number,
        DefaultValue = "0.5",
        Minimum = 0,
        Maximum = 1)]
    public float Opacity { get; set; } = 0.5f;
}
```

Discovery parses project-owned `.cs` files with Roslyn. It requires an explicit marker, a public,
non-abstract, non-generic, top-level type and an accessible parameterless constructor. Only public
settable properties with explicit designer metadata are exposed. Discovery excludes build and
repository artifact directories. It performs no `Type.GetType`, reflection, assembly loading, or
constructor invocation. C# aliases and project-owned base classes are resolved from syntax; marked
properties declared on a project base class are inherited by an opted-in concrete definition.

Supported detached custom property shapes are Boolean, Int32, finite number, TimeSpan, known
easing, explicitly described enum, ARGB color, and string. Arbitrary nested CLR objects, delegates,
services, Brushes, and factory expressions are deliberately not deserialized. A missing or renamed
custom effect type stays in `.mfdesign` as an unavailable entry that can be kept, reordered, or
removed; generation reports it and skips unsafe code rather than destroying the definition.

`AnimationDefinition` subclasses can carry the same source metadata and remain code-first.

## Animation Recipe

Open **Behavior → Animation Recipe** on a control. Enter `Click` on the first line and one
step per subsequent line. This example dims and restores the control on activation.

```text
Click
Opacity 0.45 140 EaseOut
Opacity 1 240 BlendEaseInOut 0.6
```

Each step gives a property, target, duration in milliseconds, and registered easing ID.
Targets are `Opacity` from 0 to 1, uniform `Scale` from 0.5 to 2, and `Rotation` from
−180 to 180 degrees. Use a decimal point. Supported IDs are `Linear`, `EaseIn`, `EaseOut`,
`EaseInOut`, and `BlendEaseInOut`. The last takes a strength from 0 to 1. Zero selects
linear progress and one selects the framework's ease-in-out curve.
A step also accepts a single parameterized token from the same catalog. For example,
use the following draft to compare a quartic scale and an elastic rotation.

```text
Click
Scale 0.8 400 Power:InOut:4
Rotation 45 800 Elastic:Out:0.5:3
```

Use canonical numbers such as `4` and `0.5` without redundant zeroes. Parameterized
scale stays between its starting and target values even when the curve overshoots.
For custom C# delegates, configure the animation directly in application code.

Play runs the current draft on a stock sample. Stop resets the sample and Restart begins again
from that baseline. Playback uses the production scheduler and respects its reduced-motion policy.
A recipe is limited to 2,048 characters, eight steps and two seconds of authored duration.
A separate three-second preview deadline cancels active work even if policy scales its duration.
Unsupported recipes show a diagnostic and are retained in the document. Change or remove them
explicitly in the editor. Closing the editor ends its preview. OK and Remove use the ordinary
property history, so Undo and Redo restore the previous value.

The Designer stores the recipe as text data in format 4. Readers that predate the recipe
capability reject this format. Generation emits an `AnimationRecipeEffect` in the existing
`InteractionEffects` collection. Reverse import accepts the generated literal form. The
application activates the same sequence on `Click`, including keyboard activation for controls
that raise it. Another activation replaces the run and starts from the current values.
Inherited recipes belong to their declaring design.

## Generation and reverse synchronization

Generation preserves interaction-effect order and emits the actual runtime APIs:

```csharp
button1.InteractionEffects.Add(new ModernFormsNext.Animations.PressScaleEffect {
    PressedScale = 0.96f,
    Easing = ModernFormsNext.Animations.Easings.EaseOut
});
```

Layout and visual-state transitions similarly emit `LayoutTransition` and
`StyleTransitions.Add(...)`. The reverse parser supports the complete subset emitted by the
generator. It does not evaluate factories, locals, arbitrary method calls, or user expressions;
unsupported syntax produces diagnostics.

Visual-state transition entries also expose `Brush colors` (`Srgb` or `LinearSrgb`) and
`Extended brush morphing`. The document stores only optional closed enum/Boolean fields;
generation emits a known `BrushInterpolationOptions` initializer, and reverse synchronization
accepts only its known members and literals. Defaults stay absent in existing documents. Editing
duration/easing preserves these options. Static preview validates the metadata without installing
or scheduling motion; the generated runtime application applies the selected brush policy.

The Visual Studio host passes the same source-discovered descriptors into save/generation and
reverse import. The existing Designer, Designing, and CodeGeneration project references are already
included in the VSIX; no application assembly is added to the extension process.

## Current limitations

- Project-defined easing delegates and executable `AnimationDefinition` subclasses remain code-first.
- Live playback is scoped to the recipe dialog sample. The static design surface keeps authored
  animation and effect data inert.
- Android runtime animation integration is implemented. Broad emulator and physical-device frame,
  lifecycle, setting-change, and rendering validation remains outstanding.

## Manual Visual Studio smoke test

For a host-level check, open a Form `.mfdesign`, select a Button, add `PressScaleEffect` and
`RippleEffect`, change their order and easing, configure a 200 ms Layout Transition and one
Normal-to-Hover Visual State Transition, then save. Inspect the sibling `.Designer.cs`, close and
reopen the designer, and run the application. Confirm the order and values survive, the generated
file alone changes, and runtime behavior begins only after the application starts. A project-owned
effect can be checked with the explicit attributes shown above; its throwing constructor must not
run while the designer or editor is open.

See [Designer architecture](designer-architecture.md), [Animations](animations.md), and
[Composable animations](composable-animations.md). The
[central known-limitations index](known-limitations.md) tracks the remaining boundaries.
