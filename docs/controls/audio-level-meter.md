# AudioLevelMeter

Displays supplied numerical channel levels or precomputed frequency bands. The application owns the source and decides when to submit data. The control has no device, permission, recording, playback or signal analysis API.

Type `ModernFormsNext.AudioLevelMeter` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

The examples continue in one UI method with an existing `Form form`. All readings are simulated.

## Quick start

```csharp
var meter = form.Controls.Add(new AudioLevelMeter { AccessibleName = "Simulated levels" });
long stream = meter.Reset("Left", "Right");
meter.TrySubmit(stream, TimeSpan.Zero, [0.25f, 0.5f]);
```

## Configuration example

```csharp
var spectrum = form.Controls.Add(new AudioLevelMeter
{
    Top = 64, Height = 120, AccessibleName = "Simulated spectrum",
    Orientation = Orientation.Vertical, MirroredSpectrum = true,
    Logarithmic = true, WarningColor = SKColors.Gold, RefreshRate = 30
});
spectrum.TrySubmit(spectrum.StreamToken, TimeSpan.Zero, [-6f],
    [-48f, -20f, -12f, -3f], AudioLevelUnit.Decibels);
```

## Interaction example

```csharp
var reset = form.Controls.Add(new Button { Top = 200, Text = "Reset" });
reset.Click += (_, _) =>
{
    long replacement = meter.Reset();
    // A late observation from the original stream is rejected.
    bool accepted = meter.TrySubmit(stream, TimeSpan.FromSeconds(2), [1f, 1f]);
    meter.TrySubmit(replacement, TimeSpan.Zero, [0f, 0f]);
};
```

## Properties

| Property | Default | Meaning |
| --- | --- | --- |
| `Orientation` | Horizontal | Bars rise rightward or upward. |
| `MirroredSpectrum` | false | Draw the last supplied bands symmetrically about the center. Empty bands clear the spectrum. |
| `Logarithmic` | false | Map linear amplitude x to log10(1 + 9x) for drawing, preserving both endpoints. |
| `ShowLabels` | true | Reserve up to a third of each channel bar for its name. Narrow labels can be ellipsized. |
| `Segments` | 24 | Maximum segments per bar or half spectrum, 1–128. Small controls fit fewer. |
| `SegmentSpacing` | 1 | Logical pixels between segments, 0–16. |
| `Gradient` | true | Interpolate segment colors up to the warning threshold. |
| `LevelColor` | null | Base color, falling back to the theme accent. |
| `WarningColor` | null | Warning color, falling back to the theme warning color. |
| `ClipColor` | null | Clip indicator color, falling back to red. |
| `WarningThreshold` | 0.75 | Inclusive linear segment threshold in (0, 1]. |
| `ClipThreshold` | 1 | Inclusive linear clip threshold in (0, 1], taking precedence over warning. |
| `Attack` | 0 | Milliseconds for a full-scale rise, 0–60000. |
| `Release` | 200 | Milliseconds for a full-scale fall, 0–60000. |
| `PeakHold` | 500 | Milliseconds to hold channel peaks and clipping, 0–60000. |
| `PeakDecay` | 1000 | Milliseconds for a peak to fall one full scale after hold, 1–60000. |
| `RefreshRate` | 60 | Maximum data frames per second, 1–240. Actual cadence depends on dispatcher availability. |
| `Paused` | false | Reject new data and freeze the display until resumed. |
| `ValueText` | Level 0% | Read-only named percentages and CLIP flags. |
| `ChannelCount` | 1 | Number of channels configured by Reset. |
| `StreamToken` | 0 | Current generation. Capture once per producer. |

Invalid property ranges throw `ArgumentOutOfRangeException`. Rendering options leave layout bounds unchanged. The default size is 240 by 48 logical pixels.

## Methods and behavior

Configure, inspect, reset and dispose on the UI thread. Only `TrySubmit` accepts calls from worker threads. Capture the token before starting a worker. Use a common nonnegative, strictly increasing timestamp sequence per stream. Duplicate and older times return false, as do stale tokens, paused or disposed meters, missing channels, invalid units, nonfinite numbers and more than 128 bands. Rejected data does not advance the timestamp.

Supply exactly one value per channel and zero to 128 precomputed bands in ascending frequency order. The same unit applies to both spans. Linear amplitude saturates to [0, 1]. In dBFS, -96 and below become silence, 0 and above become full scale, and intermediate values use 10^(dB/20). The caller can reuse both buffers immediately after return. Avoid mutating either span during the call.

The shared render dispatcher has at most one pending drain or timer for the meter. It keeps the newest channels and bands plus the largest supplied level per channel since the last drain. A burst of 25%, 100%, 25% thus displays 25% with a held full-scale peak and CLIP. This describes the supplied metrics only. The spectrum displays instantaneous bands, with channel state still available through `GetChannel(index)` and `ValueText`.

The source timestamp orders observations. The scheduler's monotonic clock measures display time, including partial frames across the hold boundary. Attack and release move linearly toward the latest target. A zero duration snaps. The last target persists until replaced, so submit zeros to indicate silence. A held peak decays toward that target. A supplied maximum meeting the inclusive clip threshold starts a hold when applied. An impulse appears for at least one frame. A steady high reading remains flagged even after the hold expires. Repainting or smoothing the bar never renews the hold. After a long idle, the first quiet reading therefore clears CLIP immediately and the peak decays toward the lower target.

Each scheduled frame samples the current animation policy. Switching to reduced motion, disabling animations or setting duration scale to zero snaps the bar on the next frame and drops the peak directly to the current target when its hold ends. Clip timing and the refresh limit still apply. Restoring motion affects subsequent changes without replaying old transitions.

`Reset()` clears the display, pending data and ordering history, preserves pause and names, and returns a new token. Provide one to sixteen nonblank names of at most 64 characters to replace channels. Invalid labels throw before replacement. Removing the meter or its enclosing panel, hiding an ancestor, or hiding the containing window cancels queued work and suspends the display. While hidden or detached the meter still accepts bounded observations, whereas pause rejects them. Showing, reattaching or resuming applies buffered data without counting suspended time. A standalone visible `SkiaControlSurface` needs no window. Disposal cancels pending operations and rejects further submissions.

## Events

Submission only buffers data. The UI applies the frame, updates the text, invalidates changed visuals and then notifies accessibility clients of changed values at most four times per second. Reset publishes silence synchronously and uses the same notification limit. There is no per-observation event.

## Platform support

Windows is primary. Android support is experimental. The managed surface, semantic mapping and deterministic scaled snapshots can be exercised without a device. They do not establish physical display scaling or screen reader speech. See the [platform matrix](../platforms/android.md).

## Designer support

The appearance, timing, threshold and pause properties expose ordinary property metadata and defaults. Set nullable color overrides in code if the host lacks a color editor. Configure channel names and streams in code. Tokens, counts, submitted data and the read-only text are excluded from property editing. See the [Designer host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Assign a stable `AccessibleName`. The read-only graphic exposes channel text as its value and default description. On Windows, the read-only UI Automation Value pattern exposes the same text even when a custom `AccessibleDescription` supplies separate help text. Android exposes the value as a state description. It has no tab stop or editing action. Use separate keyboard and touch accessible buttons for pause and reset. Clipping is also indicated by text.

## Related guides and API

- [Control fundamentals](control-fundamentals.md)
- [Shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/AudioLevelMeterPanel.cs)
- [API reference](<xref:ModernFormsNext.AudioLevelMeter>)
