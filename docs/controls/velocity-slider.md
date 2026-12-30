# VelocitySlider

Hold a direction to move through a list or timeline. Releasing the control stops movement and returns the thumb to the center. The application owns the position.

Type `ModernFormsNext.VelocitySlider` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). These examples continue in one UI-thread method with a `Form form` and the [standard imports](control-fundamentals.md#example-setup).

## Quick start

```csharp
var rate = form.Controls.Add(new VelocitySlider {
    AccessibleName = "Preview speed", Bounds = new Rectangle(16, 16, 300, 48)
});
```

## Configuration example

```csharp
rate.DeadZone = 0.2;
rate.ResponseExponent = 2;
rate.Step = 0.05;
rate.KeyboardStep = 0.25;
rate.NegativeColor = Theme.AccentColor2;
```

## Interaction example

```csharp
double seconds = 60;
rate.Repeat += VelocityAdapters.SeekPreview(delta => {
    seconds = Math.Clamp(seconds + delta.TotalSeconds, 0, 120);
    form.Text = $"Preview at {seconds:F1} seconds";
}, 30);

var chapters = form.Controls.Add(new Panel {
    AutoScroll = true, Bounds = new Rectangle(16, 80, 300, 160)
});
for (int i = 0; i < 40; i++)
    chapters.Controls.Add(new Label { Top = 30 * i, Text = $"Chapter {i + 1}" });
var scroll = form.Controls.Add(new VelocitySlider {
    AccessibleName = "Chapter scroll speed", Bounds = new Rectangle(16, 248, 300, 48)
});
scroll.Repeat += VelocityAdapters.Scroll(chapters.VerticalScrollProperties, 260);
```

## Properties

| Property | Contract |
| --- | --- |
| `Rate` | Read-only signed output from -1 to 1. Zero at rest. |
| `DeadZone` | Fraction of each half track ignored around the center, initially 0.1. Must be at least zero and below one. |
| `ResponseExponent` | Positive power applied to the remaining travel after rescaling to [0, 1]. One is linear. |
| `Step` | Pointer output spacing from zero (continuous) through one. Nearest step, ties away from zero. Full travel always produces unit magnitude. |
| `KeyboardStep` | Arrow increment in (0, 1], initially 0.1. |
| `Orientation` | Horizontal by default. Set vertical bounds explicitly when changing axis. |
| `Inverted` | Reverses the resolved direction. Initially false. |
| `AnimateReturn` | Enables a 150 ms eased visual return on normal release, subject to motion policy. Initially true. |

Nonfinite numbers, out-of-range values and undefined axes throw `ArgumentOutOfRangeException`. Changing the input configuration resets the current request. The default size is 200 by 40 logical units. Nullable Skia colors `ThumbColor`, `TrackColor`, `CenterColor`, `PositiveColor` and `NegativeColor` override the theme per instance. Assign null to follow theme changes again. Color changes repaint without changing layout. High contrast takes precedence over these colors.

## Methods and behavior

Use the control on its UI thread. Press the primary button or drag along the track. Positive travel is right in left-to-right layouts, left in horizontal RTL and up on a vertical track. Inversion applies last. One touch owns the request. Inside a scrollable parent, output waits for the drag threshold. A drag along the slider takes priority and a perpendicular gesture can scroll the parent.

Press the corresponding arrow to request one keyboard increment. Repeated presses increase the magnitude up to one. Reversal starts at one increment in the new direction. Home and End request the two endpoints. Releasing the owning key stops movement. Escape and Android Back cancel a current request.

Call `Reset()` before rebinding a still-mounted row, even if the new item uses the same control. Cancellation discards pending elapsed time and stops the timer and animation. Capture loss, focus loss, hiding, disabling an ancestor, detachment, window deactivation, application backgrounding and disposal also cancel. Returning to the foreground never resumes an old request.

## Events

1. `Started` opens a session, possibly still in the dead zone.
2. `RateChanged` reports the committed rate. Read `Rate` synchronously.
3. `Repeat` reports nonzero intervals on the UI thread. The timer requests ticks about every 16 ms. Each event uses actual monotonic elapsed time, including a delayed callback. Before a change or ordinary release the previous interval is settled. Multiply `Distance` by units per second exactly once.
4. Output reaches zero before `Ended`. Returning to the dead zone already reports zero, so releasing there does not repeat it. A session that never moved also ends with one zero. Visual return emits no movement.

A handler that pumps input can receive a move, reversal or ordinary release while reporting a previous interval. The control records each arrival time and processes these samples in order once the current notification returns. For example, 100 ms at full speed followed by 400 ms in a callback before reversing and 200 ms at full reverse gives a net 300 ms of forward motion. Cancellation via `Reset()` takes effect immediately, stops further delivery of the interval and drops queued samples.

A terminal zero cannot start a new session. An `Ended` handler can start one, which stops further delivery of the old end notification so observers cannot read the new rate as an old terminal value. A throwing repeat handler cancels the request. If cleanup also throws, the original error comes first in an `AggregateException`. Avoid blocking the UI thread.

Adapters return handlers owned by the caller. Keep the delegate and unsubscribe when replacing a target. Create one scroll handler per axis to keep fractional movement independent. Preview seeking forwards signed deltas and leaves clamping and playback to the application.

## Platform support

Windows is the primary target. The native test uses separate process-owned HWNDs for activation and a separate UI Automation client. DPI messages at 96 and 216 DPI are injected. This does not certify physical monitor transitions or a physical Alt+Tab sequence. Android is experimental. Managed tests use the Android window implementation with injected density (including 2.25×), live light and dark themes, 1.5× text, Back, focus changes and accessibility actions. Physical gestures, TalkBack and device-specific theme transitions still require device checks.

## Designer support

The C# Designer round-trip example covers `Orientation`, `Inverted`, `AnimateReturn`, `DeadZone`, `ResponseExponent`, `Step` and `KeyboardStep`. Configure colors and subscribe to adapters in application code. The current rate and active interaction are transient. The detached Designer renderer uses the theme without querying a live window’s platform settings. Source round-trip and detached rendering tests do not establish Visual Studio shell behavior.

## Accessibility and practical considerations

Provide a meaningful `AccessibleName` and show the destination position separately. Focus is visible with keyboard cues. The slider exposes a read-only signed range because assigning an indefinite rate could cause runaway motion. Increment and decrement perform a bounded impulse equal to 100 ms at one keyboard step, followed immediately by zero. Android maps these actions to forward and backward adjustment. Use keyboard input for sustained movement. Reduced motion skips the visual return. Switching to high contrast or reduced motion during a return settles the thumb at the center. Detached controls reject accessible nudges.

## Related guides and API

- [TrackBar](track-bar.md) for a persistent integer setting
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/VelocitySliderPanel.cs)
- [VelocitySlider API](<xref:ModernFormsNext.VelocitySlider>)
