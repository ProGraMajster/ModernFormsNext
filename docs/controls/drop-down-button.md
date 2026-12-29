# DropDownButton

Use a DropDownButton when every activation should ask for a choice. For example,
a Send button can offer Email and Chat without choosing either by default.

Type `ModernFormsNext.DropDownButton` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md).

Run the examples together on the UI thread with an existing `Form form`.
See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var channels = new ContextMenu();
var send = form.Controls.Add(new DropDownButton {
    Text = "Send", DropDownMenu = channels, Bounds = new Rectangle(24, 24, 180, 40)
});
channels.Items.Add(new MenuItem("Email") {
    Command = new DelegateCommand(() => form.Text = "Email selected")
});
channels.Items.Add("Chat", onClick: (_, _) => form.Text = "Chat selected");
form.Closed += (_, _) => channels.Dispose();
```

## Configuration example

```csharp
send.ContentAlignment = ModernFormsNext.ContentAlignment.MiddleLeft;
send.DropDownOffset = new Point(0, 4);
send.StyleOpen.BackgroundColor = SKColors.Navy;
send.StyleOpen.ForegroundColor = SKColors.White;
```

## Interaction example

```csharp
var offline = form.Controls.Add(new CheckBox {
    Text = "Offline", Bounds = new Rectangle(24, 120, 180, 32)
});
send.DropDownOpening += (_, e) => {
    e.Cancel = offline.Checked;
    if (e.Cancel) form.Text = "Connect before sending";
};
send.DropDownClosed += (_, e) => form.Text = e.Reason.ToString();
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `DropDownMenu` | `ContextMenu?` | null | Borrowed source. Replacing it closes an open menu. |
| `Image` | `SKBitmap?` | null | Borrowed image drawn at 16 logical pixels, before the text. |
| `ContentAlignment` | `ContentAlignment` | MiddleCenter | Aligns the image and single-line text together inside padding. |
| `ShowChevron` | `bool` | true | Reserves a chevron at the edge without a separate hit target. |
| `ChevronAtStart` | `bool` | false | Places the chevron at the reading start instead of the end. |
| `OpenAbove` | `bool` | false | Prefers above the anchor instead of below. |
| `DropDownOffset` | `Point` | (0, 0) | Logical pixels, positive right and down. |
| `MatchButtonWidth` | `bool` | true | Uses at least the anchor width. False uses content width. |
| `StyleOpen` | `ControlStyle` | Highlighted border | Expanded feedback, including when the chevron is hidden. |
| `IsDropDownOpen` | `bool` | false | Read-only state for this button. |

## Methods and behavior

Click or tap anywhere on the button, press Enter, Space or Alt+Down, or call
`ShowDropDown()`. A missing, empty, disposed or disabled menu, an unavailable
anchor or a nested opening request returns false. Use Up and Down to highlight
enabled choices and Enter or Space to accept one. Escape and `HideDropDown()`
close without a choice. Outside input can move focus to another control.
Escape, selection and programmatic collapse restore focus only to a still
eligible anchor on the original form.

The next opening measures the menu, aligns its left edge (right in RTL) and
applies the offset. If the preferred side overflows, the button tries the
opposite side and constrains placement to the work area. The existing popup
backend enforces final bounds. Keep menus short enough for the available screen.
Changing alignment, image or chevron repaints the existing button bounds.
After editing an active style call `Invalidate()`.

A button borrows the bitmap and menu. Keep both alive while in use and dispose
them in the owning application. The menu owns its items and popup. A button can
reuse a menu on another form by retiring the old native popup. For direct
[ContextMenu.Show](context-menu.md) calls keep a separate instance per form.

## Events

`DropDownOpening` can cancel before presentation. Only a successful opening
raises `DropDownOpened`. `DropDownClosed` reports `Escape`, `Programmatic`,
`ItemClicked`, `Dismissed` (including outside input), `MenuChanged` or
`AnchorUnavailable`. Dismissal precedes the chosen item's Click and command.
Place actions on the items. The inherited pointer Click has no primary command.
Wait until the current show, close or item callback has returned before reopening.

## Platform support

Windows is the primary runtime. Experimental Android uses the Activity-backed
Form and its popup surface. A standalone windowless surface cannot present a menu.
See the [Android matrix](../platforms/android.md).

## Designer support

The Designer discovers the public control in the Toolbox. Configure text,
accessible name, alignment, chevron and placement in the property grid.
Assign the live menu, commands, bitmap and open style in application code.

## Accessibility and practical considerations

The button publishes Expand or Collapse with a single accessible name. Text
is the fallback. Set a localized `AccessibleName` for image-only buttons.
Menu items belong to the separate popup accessibility root.

In ControlGallery select **DropDownButton**. Try the Send label, chevron and
mail icon. Select Email or Chat to increment the counter once. Try Escape,
**Cancel opening** and **Switch theme**. The labels follow the current UI
culture for English, German and Polish.

## Related guides and API

- [Commands](../commands.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/DropDownButtonPanel.cs)
- [API reference](<xref:ModernFormsNext.DropDownButton>)
