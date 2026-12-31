# ColorPicker

Type `ModernFormsNext.ColorPicker` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Panel](panel.md).

Use a docked picker to edit a local draft, then apply it to a theme. The three
examples run in sequence on the UI thread with an existing `Form form`.
See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var picker = form.Controls.Add(new ColorPicker {
    Dock = DockStyle.Fill, AllowEmpty = true,
    DefaultColor = Theme.AccentColor, Value = Theme.AccentColor
});
```

## Configuration example

```csharp
picker.UseHueRing = true;
picker.ShowDefault = true;
picker.AddPresets("Brand", ("Sea", SKColors.Teal), ("Sun", SKColors.Orange));
var example = new Label { Text = "Preview" };
picker.PreviewContent = example;
```

## Interaction example

```csharp
picker.PreviewChanged += (_, _) =>
    example.BackColor = picker.PreviewValue ?? picker.DefaultColor;
picker.Committed += (_, _) =>
    Theme.AccentColor = picker.Value ?? picker.DefaultColor;
picker.Preview(new SKColor(0, 0, 0, 0));
picker.Commit();
picker.Clear();
picker.Cancel(); // Restores explicit transparent black.
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Value` | `SKColor?` | White | Committed source. Assignment discards pending input silently. |
| `PreviewValue` | `SKColor?` | White | Current draft including the opt-in unset state. |
| `AllowEmpty` | `bool` | false | Enables Clear and null. Disabling resolves an unset source to DefaultColor. |
| `AlphaEnabled` | `bool` | true | Locks editing when false. The source may still replace alpha. |
| `Compact` | `bool` | false | Presents a trigger with an owned popup. |
| `Expanded` | `bool` | true | Shows numeric editors, sliders and preset groups. |
| `Spacing` | `int` | 6 | Logical pixels between sections, clamped to 0–16. |

Use `ShowSpectrum` for the saturation/value box and `ShowHue` for the strip
or clockwise `UseHueRing`. `ChannelsFirst` reverses their layout relative to
the fields. Narrow layouts stack sections and scroll. `ShowMore` controls the
disclosure independently of `Expanded`. Set `ShowRgb`, `ShowHsv`,
`ShowChannelSliders`, `ShowAlphaInput`, `ShowAlphaSlider` and `ShowHex`
individually. The hex field remains available when collapsed.

`ShowPrevious`, `ShowPreview` and `ShowDefault` show the committed, draft
and reset colors in order. A slash indicates unset. Transparency reveals
the checkerboard. Customize `MarkerColor`, `CheckerColor` and the ring's
`FocusColor`. Supply detached controls for `PreviewContent` and
`ActionContent`. The picker disposes attached content. Replacing a slot
returns the old control to the caller without disposing it.

## Methods and behavior

- Type decimal RGB and alpha bytes from 0 to 255. Hue uses 0–360 degrees
  with 360 wrapping to zero. Saturation and brightness use 0–100 percent
  with a decimal point. Gray retains hue and black also retains saturation.
- Type six RGB digits or eight **AARRGGBB** digits. The leading # is optional.
  `ShowHexPrefix` controls output. Six digits retain alpha. With alpha locked,
  eight digits are rejected and presets and Reset retain the current alpha.
  An unset draft falls back to the committed color, then the default.
- Text stays local until focus leaves or Enter is pressed. A partial edit
  such as `#12` is restored on validation. Enter on invalid input leaves
  the previous draft pending. Apply accepts the last valid draft.
- `Preview`, `Clear`, `Reset` and preset buttons change the draft. Apply
  or Enter in a valid field commits. Escape or Cancel restores the committed
  color and its HSV coordinates. Outside popup dismissal cancels.
- `OpenPopup` needs a visible enabled compact picker on a form. The popup
  hosts the same editors and returns focus to the trigger on dismissal.
  Enter on the trigger opens the popup and selects the hex text if visible.
  Tab and Shift+Tab follow the displayed sections, including the channel
  order, preset rows before actions and automatic scrolling to focused fields.
  For modal editing use `await new ColorDialog().ShowDialog(form)`.
  Only OK transfers a non-null result to the dialog's Color property.

## Events

`PreviewChanged` follows an effective draft color change, including a
restoring Cancel. `Committed` follows a changed commit. An unchanged commit
or retained hue adjustment on gray raises neither. Reentrant edit commands
are ignored during notification. Replacing the source or disposing the picker
stops delivery of the superseded event. A binding that echoes the same source
during refresh is coalesced. Eight consecutive conflicting source replacements
raise `InvalidOperationException` to keep the UI responsive. Resolve the conflict
and assign the latest source again to synchronize all fields.

A failure after saving leaves the committed color intact. The picker still
attempts notification and dismissal. If several observers throw, the resulting
`AggregateException` retains their errors in order.

## Platform support

Windows is primary. [Android](../platforms/android.md) is experimental.
Managed pointer and accessibility checks do not qualify physical touch,
TalkBack or IME behavior.

## Designer support

Boolean section flags and integer spacing can round-trip as designer literals.
Configure nullable values, event handlers, content and preset rows at runtime.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Keep the named numeric or hex fields available for keyboard entry. The hue
ring also accepts arrow keys. Tab through channel controls and use More to
restore collapsed sections. Use a scrolling host for very small viewports.

## Related guides and API

- [ColorBox](color-box.md) and [HueSlider](hue-slider.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/ColorPickerPanel.cs)
- [API reference](<xref:ModernFormsNext.ColorPicker>)
