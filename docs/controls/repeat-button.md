# RepeatButton

Use a repeat button for a reversible step such as adjusting zoom. Use an ordinary
[Button](button.md) for a single action such as submitting a form.

Type `ModernFormsNext.RepeatButton` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Button`](button.md).

The examples continue in one UI-thread method with an existing `Form form`.
See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
int percent = 100;
var zoomIn = form.Controls.Add(new RepeatButton
{
    Text = "Zoom in", Bounds = new Rectangle(20, 20, 160, 56)
});
```

## Configuration example

```csharp
zoomIn.InitialDelay = 400;
zoomIn.RepeatInterval = 180;
zoomIn.Acceleration = 20;
zoomIn.MinimumInterval = 60;
```

## Interaction example

```csharp
DelegateCommand? zoom = null;
zoom = new DelegateCommand(() =>
{
    percent += 10;
    form.Text = $"Zoom {percent}%";
    zoom!.RaiseCanExecuteChanged();
}, () => percent < 200);
zoomIn.Command = zoom;
```

Hold the button until 200%. The final notification disables the control and
stops its timer even though the pointer is still down. Releasing adds no step.
The Gallery uses one command with signed parameters for both directions.

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `InitialDelay` | `int` | 500 | Milliseconds to the first timed click, at least 1. |
| `RepeatInterval` | `int` | 100 | Milliseconds from the first timed click to the next, at least 1. |
| `ClickOnPress` | `bool` | false | Add an immediate click on down and suppress the release click. |
| `Acceleration` | `int` | 0 | Milliseconds subtracted after each complete interval, at least 0. |
| `MinimumInterval` | `int` | 30 | Acceleration floor in milliseconds, at least 1. A floor above the starting interval disables acceleration. |

All integers accept up to `int.MaxValue`. Smaller than allowed values throw
`ArgumentOutOfRangeException` on assignment. Settings apply to the next press
without requesting layout or repaint.

## Methods and behavior

- Hold the primary mouse button, a touch contact or Space. A short press
  clicks once on release inside. With the example settings, timed clicks
  are due at 400, 580, 740 and 880 ms, eventually every 60 ms.
  An immediate click leaves these deadlines unchanged. Once any click fires,
  release cannot add another. Repeated Space down events share one gesture.
- A late UI dispatcher tick fires once. The next interval starts after the
  handler returns. A busy UI thread can delay activation. Keep handlers short.
- The first contact owns the gesture. Another finger on the same button
  cannot take over a canceled hold. A Space release handled by the window
  also stops the timer and suppresses a pending release click.
- Moving outside pauses the timer and clears pressed feedback. Returning under
  capture waits a full initial delay and retains acceleration progress. An
  outside release, a canceled touch or takeover by a scroll gesture ends the
  press. Touch tap eligibility follows the surface drag threshold.
- Capture or focus loss, window deactivation, hiding, disabling, detaching
  and disposing cancel the corresponding press. The button owns its UI timer.
  Configure and dispose the control on its UI thread.
- Enter, `PerformClick()` and accessible Invoke request one activation each.
  These do not start repetition.

## Events

Each activation uses the inherited button path. It checks enabled state and
command eligibility, applies the dialog result, raises Click and rechecks
the current command with its current parameter and target before execution.
The command may be null. A false predicate disables further activation.
A throwing Click handler prevents command execution and ends repetition.

## Platform support

Windows is the primary target. Android is experimental. The shared input
surface routes touch and keyboard input. See the [platform matrix](../platforms/android.md)
for device qualification.

## Designer support

The toolbox discovers the public control. Edit the five scalar settings
in the property grid. Assign runtime commands, parameters and targets in code.
The preview does not start a hold.

## Accessibility and practical considerations

Provide descriptive text or an accessible name. Keep a single step useful
for users of Invoke. The inherited button renderer supports text, images,
focus cues and `StylePressed`. Allow room for scaled text in both themes.

## Related guides and API

- [Commands](../commands.md) and [accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/RepeatButtonPanel.cs)
- [API reference](<xref:ModernFormsNext.RepeatButton>)
