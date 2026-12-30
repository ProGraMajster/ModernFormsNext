# DisabledReasonPresenter

Type `ModernFormsNext.DisabledReasonPresenter` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Button](button.md). Use a separate, reachable help button when an action cannot run.

The examples continue in one UI-thread method with an existing `Form form`.
See [example setup](control-fundamentals.md#example-setup) for imports and ownership.

## Quick start

```csharp
var save = form.Controls.Add(new Button { Text = "Save", Enabled = false });
var why = form.Controls.Add(new DisabledReasonPresenter {
    Target = save, Reason = "Select a row", Bounds = new(0, 40, 200, 44)
});
```

The reason appears inline. Tab to the help button and press Space or Enter, or tap it
to display anchored help. Ordinary tooltips and hit testing on Save stay unchanged.

## Configuration example

```csharp
var dates = form.Controls.Add(new Panel { Enabled = false, Bounds = new(0, 100, 210, 44) });
var due = dates.Controls.Add(new DateTimePicker { Dock = DockStyle.Fill, AccessibleName = "Due date" });
var dateHelp = form.Controls.Add(new DisabledReasonPresenter {
    Target = due, IncludeInherited = true, IndicatorText = "Why no date?",
    Reason = "Choose a project.", Details = "Dates belong to a project.",
    Bounds = new(0, 152, 210, 44)
});
```

Keep the presenter outside the disabled group. A disabled presenter cannot offer help.
Assign each unavailable field its own reason. Reserve space in logical pixels for the
caption and scaled text. The button uses ellipsis by default.

## Interaction example

```csharp
var status = form.Controls.Add(new Label { Top = 208, Width = 240 });
dateHelp.Command = new DelegateCommand(() => status.Text = dateHelp.Reason);
var select = form.Controls.Add(new Button { Top = 248, Text = "Select" });
select.Click += (_, _) => {
    dates.Enabled = true;
    save.Enabled = true;
};
```

Use a dedicated help command. Its availability controls the help button independently.
The presenter never calls the target command or changes the date.

## Properties

| Property | Default and behavior |
| --- | --- |
| `Target` | Null detaches. Assign a borrowed control in the same tree. Disposed targets and other presenters are rejected. |
| `Reason` | Empty hides the button. Whitespace also suppresses presentation. |
| `IndicatorText` | Empty or whitespace shows the reason inline. A short caption selects indicator mode. |
| `Details` | Empty. Extra plain text follows the reason in help and the accessible description. |
| `IncludeInherited` | False suppresses help whenever a target ancestor is disabled, even if the target is also locally disabled. True uses effective availability including ancestors. |

## Methods and behavior

Set string properties to null or empty to reset them. Set `IncludeInherited` to false
to restore the default policy. The presenter manages `Text`. Explicitly setting
`Visible = false` suppresses help until `Visible = true` resumes automatic visibility.
Changing the target, caption or availability dismisses open help. Movement, scrolling,
resize and reparenting recheck the intersection with ancestor client rectangles.
Arbitrary sibling occlusion and nonrectangular masks are outside this check.

The form or parent owns the button. Dispose a removed presenter or clear its target
when finished. Disposal retires the owned tooltip and subscriptions. Targets and
commands remain application-owned. Use the UI thread throughout.

Target is a strong, borrowed reference. Clear it before caching a presenter separately
from its target, especially across forms. A target on a different window or surface
cannot expose help through this presenter. Detaching the presenter subtree removes
the description and retires the popup, including when the target travels with it.
The presenter stops watching the target while detached. On reattachment it clears a
target disposed in the meantime and restores help only for a live eligible target.

## Events

Activation presents help, then follows the standard button Click and Command path.
A callback that retargets, hides or disposes the presenter invalidates the pending
activation. For example, enabling the target inside Click skips the stale help command.
Escape or lost focus dismisses the explanation. Effective EnabledChanged, including
command changes, updates the presenter synchronously. If the target becomes enabled
while help has focus, a selectable visible target receives focus without activation.
An unrelated focus owner keeps focus. A hidden presenter is skipped by Tab.

## Platform support

Windows uses a passive ToolTip anchored to the help button. No hover is required.
Experimental Android Form hosts depend on host popup support. A standalone
SkiaControlSurface has no popup owner and toggles the caption in place. Without
a custom indicator or details it starts with “Why unavailable?”. Provide room
for the full text or use a help command for longer content. Managed touch and
accessibility checks do not certify a device, magnification or TalkBack.

## Designer support

The data properties Reason, Details, IndicatorText and IncludeInherited expose
serializable metadata and reset defaults. Assign Target and commands in application
code after construction. The Designer cannot preview live eligibility without a target.

## Accessibility and practical considerations

Use a meaningful caption or AccessibleName for each help button. The default control
peer appends visible explanations to the current description without overwriting
AccessibleDescription. Custom peers overriding Description must preserve the base
result to include these explanations. Existing accessibility help takes precedence
over description in platform help mappings. Keep sensitive data out of help text.

## Related guides and API

[Button](button.md) · [DateTimePicker](date-time-picker.md) · [ToolTip](tool-tip.md).
Open **Disabled reason** in ControlGallery and toggle **Row and project selected**.
