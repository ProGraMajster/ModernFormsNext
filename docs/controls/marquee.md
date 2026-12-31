# Marquee

Type `ModernFormsNext.Marquee` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). Use this opt-in control to reveal a long status in a narrow space.
Labels and alerts retain their static defaults. The examples continue in one UI-thread method with
an existing `Form form`. See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var status = form.Controls.Add(new Marquee {
    Bounds = new Rectangle(16, 16, 200, 40),
    Text = "Platform 4 • Regional train departs at 10:45"
});
```

## Configuration example

```csharp
status.Mode = MarqueeMode.Bounce;
status.Duration = 2400;
status.LeadPause = 500;
status.EndPause = 800;
status.RepeatCount = 2;
```

## Interaction example

```csharp
var read = form.Controls.Add(new Button { Bounds = new Rectangle(16, 60, 160, 36), Text = "Read in place" });
var full = form.Controls.Add(new Label { Bounds = new Rectangle(16, 104, 240, 120), Multiline = true });
read.Click += (_, _) => { status.Stop(); full.Text = status.Text; };
status.Completed += (_, _) => full.Text = status.Text;
```

For noninteractive artwork, provide a logical size and draw once per paint. Keep the semantic equivalent in Text.

```csharp
var route = form.Controls.Add(new Marquee {
    Bounds = new Rectangle(16, 236, 200, 40), Text = "Blue route with six stops",
    Content = new MarqueeContent(new Size(420, 40), canvas => {
        using var paint = new SKPaint { Color = SKColors.DodgerBlue, StrokeWidth = 3 };
        canvas.DrawLine(10, 20, 410, 20, paint);
        for (int x = 10; x <= 410; x += 80) canvas.DrawCircle(x, 20, 8, paint);
    })
});
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Text` | `string` | empty | Full accessible value. Horizontal text uses one line. Vertical text wraps. |
| `Content` | `MarqueeContent?` | null | Optional borrowed drawing in place of text. |
| `Mode` | `MarqueeMode` | Continuous | Continuous, Single or Bounce. |
| `Orientation` | `Orientation` | Horizontal | Horizontal or Vertical. |
| `Reverse` | `bool` | false | Invert the logical starting edge and travel direction. |
| `AlwaysScroll` | `bool` | false | Also move fitting, nonempty content. |
| `Speed` | `int` | 48 | Positive logical pixels per second. |
| `Duration` | `int` | 0 | Milliseconds per traversal excluding pauses. Zero uses Speed. |
| `Gap` | `int` | 24 | Logical distance between exit and re-entry in Continuous. |
| `LeadPause` | `int` | 0 | Milliseconds before each cycle. |
| `EndPause` | `int` | 0 | Milliseconds at the far edge. |
| `RepeatCount` | `int` | 0 | Whole cycles. Zero repeats indefinitely except in Single. |

## Methods and behavior

Use the UI thread. Undefined enum values, negative settings and zero speed throw
`ArgumentOutOfRangeException`. The default viewport is 200 by 32 logical pixels before padding.
Motion requires a shown, visible window or a mounted independent Skia surface, an enabled,
visible control, positive space and overflow on the selected axis. Designer previews remain still.
A hidden window and a retired host presentation release the scheduler registration.
Horizontal starts at the left in LTR and right in RTL. Vertical starts at the top.
Single reveals the far edge once. Bounce returns after the far-edge pause. Forced fitting
content in these modes travels across the available slack, or off the edge on an exact fit.
Continuous moves the full visual out, crosses the gap and returns from the opposite side.
Only one copy is painted. Duration covers this whole journey or one leg of a bounce.

Play restarts. Pause freezes. Resume clears explicit pause. Stop restores the starting
edge until Play. Focus, hover, press, hiding, disabling and detaching suspend playback.
Text or artwork replacement, resizing, DPI, font, padding, theme, flow and path changes
reset travel while retaining explicit pause or stop. After changing thread culture,
invalidate the control to remeasure on paint. No frame requests layout or edits text.

## Events

After the final cycle the control stops, restores its starting edge, requests repaint and raises
Completed once. Handlers can restart or dispose it. Exceptions follow scheduler callback handling.
Manual Stop, pause, resets and reduced motion do not signal completion.

## Platform support

Windows is primary. The native test sends DPI messages at 96 and 216 DPI to an owned HWND.
The experimental [Android path](../platforms/android.md) uses host density, text scale and
the accessibility bridge. Managed window and surface tests cannot certify a physical screen or TalkBack.

## Designer support

Text and all scalar and enum settings above can be authored in the property grid and generated C#.
Configure Content and event handlers at runtime. The control rejects child controls.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Scheduler reduced motion disables automatic travel. Focus the control and use Home, End,
or the axis arrows, or drag with touch or mouse. Manual reveal pauses persistently.
The first active contact owns the drag. A second touch cannot replace it.
Space toggles explicit pause. Move focus and pointer away to let resumed playback run.
Offer a separate wrapping reading area sized for the full value when it matters.
Allow enough cross-axis room for scaled glyphs or artwork. The padded viewport clips visual
overflow. Drawing callbacks must respect the borrowed canvas, avoid state changes and manage
captured resources until the last paint. Replacing a drawing never disposes those resources.

## Related guides and API

- [Label](label.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/MarqueePanel.cs)
- [API reference](<xref:ModernFormsNext.Marquee>)
