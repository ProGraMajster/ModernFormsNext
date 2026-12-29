# Expander

Type `ModernFormsNext.Expander` in the `ModernFormsNext` assembly and NuGet package.
Inherits [Control](control.md). Use one for a settings section whose editor should keep
its value while hidden. Each section has its own state.

## Quick start

Continue these examples on the UI thread with an existing `Form form`.

```csharp
var section = form.Controls.Add(new Expander
{
    Text = "Profile", Width = 360, Height = 180, Padding = new Padding(8)
});
section.ContentFactory = () => new TextBox { Width = 200, AccessibleName = "Name" };
```

## Configuration example

```csharp
section.Direction = ExpandDirection.Up;
section.ToggleOnRight = true;
section.ToggleButton.Style.Border.Width = 0;
section.HeaderAlignment = ModernFormsNext.ContentAlignment.MiddleLeft;
section.ContentAlignment = ModernFormsNext.ContentAlignment.BottomRight;
section.Spacing = 10;
section.LayoutTransition = new ModernFormsNext.Animations.LayoutTransition { ApplyToDescendants = true };
```

## Interaction example

```csharp
var reset = new Button { Text = "Reset profile", Width = 180 };
section.Header = reset;
reset.Click += (_, _) => { if (section.Content is TextBox editor) editor.Text = "Work"; };
section.IsExpandedChanging += (_, e) =>
{
    if (section.IsExpanded && section.Content is TextBox editor && editor.Text.Length == 0)
        e.Cancel = true;
};
section.IsExpanded = true;
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Header` | Control? | null | Custom header replacing the Text label. |
| `Content` | Control? | null | Body retained across toggles. |
| `ContentFactory` | Func&lt;Control&gt;? | null | Creates a missing body on accepted expansion. |
| `IsExpanded` | bool | false | Bind through DataBindings with OnPropertyChanged for immediate writes. |
| `Direction` | ExpandDirection | Down | Up anchors the header at the bottom of the section. |
| `ToggleButton` | Button | owned | Style the dedicated activation area here. |
| `ToggleOnRight` | bool | false | Moves the button to the right. |
| `ToggleSize` | int | 40 | Positive minimum in logical pixels, subject to available space. |
| `Spacing` | int | 6 | Nonnegative gap in logical pixels. |
| `HeaderAlignment` | ContentAlignment | MiddleLeft | Position beside the button. |
| `ContentAlignment` | ContentAlignment | TopLeft | Position within the remaining area. |

## Methods and behavior

Assign detached controls through the slots. Replacement detaches the old control
without disposing it. Dispose detached controls yourself. The section disposes attached
children. It controls body visibility, so use IsExpanded to hide it. Use a panel
inside a slot to arrange multiple children with Dock or Anchor.

Fixed bounds reserve the body area even when collapsed. Use AutoSize for a section
that shrinks with its contents. Slot layout uses each child's requested size, or
preferred size when AutoSize is enabled. Padding surrounds both rows. A configured
LayoutTransition animates changes in bounds using the shared scheduler. Reduced
motion snaps to the target. Visibility changes are immediate.

## Events

IsExpandedChanging runs first. Cancellation skips creation and focus transfer.
On collapse, if an editor still owns focus, the toggle requests focus through normal
validation. A veto keeps the body open. A pointer can already have requested focus
on press. A throwing factory leaves the section collapsed and can be retried.
A null result throws InvalidOperationException. Return a live detached control
without modifying the section. Attached, cyclic or disposed results throw
ArgumentException. Ownership transfers after validation. If ControlAdded removes,
disposes or reparents the new body, expansion throws InvalidOperationException
and raises no completion event. The section disposes an abandoned detached result
and respects a transfer to another owner. Retry with a fresh control.
IsExpandedChanged runs after commit and layout
request. Nested state requests are ignored through both events.

## Platform support

Windows is primary. Android is [experimental](../platforms/android.md). Managed
action mapping and surface tests do not establish device or TalkBack coverage.

## Designer support

The toolbox supports scalar settings, including direction, spacing, toggle size,
alignment and expanded state. Supply children, callbacks and button styling in
runtime code after initialization. See the [Designer guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Set Text even with a custom header. Use Tab to reach the toggle and Space or Enter
to activate it. A header command handles its own click. The group exposes Expand
or Collapse according to state. Hidden editors leave keyboard traversal. Disabled
sections reject user activation. Application code can still assign IsExpanded.

## Related guides and API

- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/ExpanderPanel.cs)
- [GroupBox](group-box.md)
- [API reference](<xref:ModernFormsNext.Expander>)
