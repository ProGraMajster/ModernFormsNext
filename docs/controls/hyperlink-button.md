# HyperlinkButton

Use one link for an internal command, an application-approved HTTPS destination or both.
Choose [LinkLabel](link-label.md) for a sentence containing multiple independent ranges.

Type `ModernFormsNext.HyperlinkButton` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Button`](button.md).

Run the examples together on the UI thread with an existing `Form form`.
See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var page = form.Controls.Add(new Label { Text = "Home", Width = 260 });
var link = form.Controls.Add(new HyperlinkButton {
    Text = "Show help", Top = 50, Width = 240, Height = 48,
    CommandParameter = "Help",
    Command = new DelegateCommand(value => page.Text = (string)value!)
});
```

## Configuration example

```csharp
link.LinkBehavior = LinkBehavior.HoverUnderline;
link.FocusInset = 3;
link.VisitedLinkColor = SKColors.SteelBlue;
var preview = form.Controls.Add(new HyperlinkButton {
    Text = "Preview documentation", Top = 118, Width = 260, Height = 48,
    Destination = "https://example.org/docs"
});
```

## Interaction example

```csharp
preview.Navigating += (_, e) => {
    e.Cancel = e.Destination.AbsoluteUri != "https://example.org/docs";
};
preview.NavigationOpener = uri => {
    form.Text = uri.AbsoluteUri;
    return true;
};
preview.PerformClick();
preview.Destination = "https://example.org/private";
preview.PerformClick(); // Vetoed. The caption still shows /docs and LinkVisited is false.
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Command` | `ICommand?` | null | Availability contributes to Enabled. Raise CanExecuteChanged when availability changes. |
| `CommandParameter` | `object?` | null | Passed unchanged to the predicate and execution. |
| `CommandTarget` | `Control?` | null | Routed commands start at the link or an explicit target on the same window or surface. |
| `Destination` | `string?` | null | Null selects command only. Changing the string clears the visit. |
| `NavigationOpener` | `Func<Uri, bool>?` | null | Synchronous application callback. Return false on expected failure. |
| `LinkVisited` | `bool` | false | Visited appearance and accessible Traversed state. Clear when reusing for another command. |
| `VisitedLinkColor` | `SKColor` | Empty | Empty uses purple. Choose a color readable against the active background. |
| `LinkBehavior` | `LinkBehavior` | SystemDefault | Default and unknown values always underline. HoverUnderline and NeverUnderline are available. |
| `FocusInset` | `int` | 1 | Nonnegative logical pixels, clamped to keep the cue visible. |

## Methods and behavior

`PerformClick()`, pointer, touch, Enter, Space and accessible Invoke use the same path.
The whole control is the hit target. Assign caller-owned `Image` and use the inherited
button alignment, ellipsis and text/image layout properties. Presentation changes such
as underline and focus inset repaint without resizing. Allow room for scaled text.
The link ignores DialogResult. A disabled, hidden or disposed link does nothing.
A detached link can be activated programmatically when locally visible.

The framework never interprets Text or launches an external process. Only well-formed
absolute HTTPS addresses without credentials are accepted. Missing openers, empty
addresses, other schemes and malformed addresses block the entire combined action.
Check the precise host, port and path against application policy before opening.
For combined activation put that policy in Navigating so a veto also prevents the command.

## Events

1. After validation and a command availability check, Click runs once.
2. With a destination, Navigating receives the parsed URI. Cancel stops both operations.
3. The command is checked again and dispatched once. Routed handlers use normal
   [command routing](button.md) and can stop propagation with Handled.
4. After normal return, or successful AsyncCommand completion on the UI dispatcher,
   the opener receives the same URI. Only success of every configured operation sets
   LinkVisited. An opener failure cannot roll back a command. An earlier visit is preserved.

A command that disables the source prevents a pending opener from starting, so a combined
action stays incomplete. This protects the application from launching a second operation
after it has withdrawn availability. A successful command-only action or a successful
opener still records a visit if it disables its own link. Replacing the action or moving
the control invalidates that result.

Synchronous exceptions propagate. AsyncCommand keeps its normal fault reporting.
A canceled or failed task never opens the destination. Other ICommand implementations
signal success by returning normally. Nested activation is ignored. Rebinding, reparenting,
disposal or replacing the destination or opener during callbacks invalidates pending work.
Commands and image resources remain application-owned. Dispose the control to detach subscriptions.

## Platform support

Windows is primary. Android is experimental. The managed Android window fixture checks
scaled input and Android accessibility Click. Device and screen-reader qualification
are separate from these tests. See [Android support](../platforms/android.md).

## Designer support

Text, LinkBehavior, FocusInset and LinkVisited round-trip through the property grid,
document, C# generator and reverse parser. Use [project assets](../designer-project-assets.md)
for icons. Set the command, parameter, target, destination, policy and opener in application code.
Previewing a design cannot open the link.

## Accessibility and practical considerations

The peer exposes Hyperlink, Link, Invoke and visited state. Set AccessibleName for
an icon-only link. High contrast forces an underline and uses platform foreground
and background colors when supplied. Keyboard focus retains the framework focus rectangle.

## Related guides and API

- [LinkLabel](link-label.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/HyperlinkButtonPanel.cs)
- [API reference](<xref:ModernFormsNext.HyperlinkButton>)
