# Control

Provides the common control tree, bounds, styling and input contract. Instantiate it as a minimal surface, or derive a reusable control when behavior belongs to your component.

Type `ModernFormsNext.Control` in the `ModernFormsNext` assembly and NuGet package.
Inherits `Component`.

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new Control());
```

## Configuration example

```csharp
control.BackColor = SKColors.AliceBlue;
control.Size = new Size(120, 40);
```

## Interaction example

```csharp
control.Resize += (_, _) => form.Text = control.Size.ToString();
```

## Local decorations

Use the **Decorations** page in ControlGallery to try passive content, a keyboard-accessible
help button and an expandable explanation. The layer belongs to one control. It creates no
window or popup. Use a label, picture, shape or composite managed control as content.

```csharp
var alias = form.Controls.Add(new TextBox { Bounds = new Rectangle(20, 80, 320, 56) });
var required = new Label { Text = "*", Size = new Size(20, 24) };
var marker = alias.Adorners.Attach("required", required);
var explanation = new Label {
    Text = "Letters and numbers", Size = new Size(190, 32), Visible = false
};
alias.Adorners.Attach("explanation", explanation, ModernFormsNext.ContentAlignment.MiddleLeft);
var help = new Button {
    Size = new Size(44, 40), Text = "?", AccessibleName = "Show help",
    AccessibleDescription = "Use letters and numbers"
};
alias.Adorners.Attach("help", help, offset: new Point(-24, 0),
    zIndex: 1, interactive: true, reserve: new Padding(0, 0, 72, 0));
help.Click += (_, _) => {
    explanation.Visible = !explanation.Visible;
    help.AccessibleName = explanation.Visible ? "Hide help" : "Show help";
    if (!explanation.Visible) alias.Select();
};
alias.TextChanged += (_, _) => {
    if (alias.Text.Length > 0 && marker.IsAttached) {
        marker.Dispose();
        required.Dispose();
    }
};
```

### Placement and input

* Attach on the UI thread with a unique, case-sensitive, nonblank name and an unparented
  control of positive size. The default is middle right with zero offset and z-index zero.
  Larger z-index paints above smaller values. A later attachment wins a tie. Decorations
  paint after the owner's content and before its final focus overlay.
* Alignment uses the owner's full logical bounds. In RTL, left and right swap and the
  horizontal offset reverses. Positive Y always moves down. Set the content's size to
  expand it. The layer owns its location. Use ordinary control styles and theme resources.
  The owner's surface, geometry clip, transforms, scrolling ancestors and DPI apply to
  all decorations. Content beyond the surface is clipped. For a smaller mask, set
  `ClipGeometry` on the content. Accessibility bounds approximate the
  shape with a rectangle. A partially exposed action stays reachable. Fully clipped,
  hidden or transparent registrations leave keyboard and accessibility traversal and
  relinquish focus and capture. Showing them again does not reclaim focus.
* Passive content lets a click through to the field or an underlying action. Its subtree
  cannot receive focus or contribute a second accessible child. Use an interactive
  button with a name and description for a command. Tab and Space use its normal behavior.
  Keep essential guidance in the accessible description, including when the panel is closed.
  Never copy secrets into a caption, automation ID or description. Password protection
  on a field does not redact application-supplied content.
* The default leaves preferred size and padding alone. Optional `reserve` reduces the
  logical and scaled padded content rectangles. Each physical edge takes the maximum
  requested inset across registrations, including hidden ones. This keeps the text viewport
  stable as help opens. A multiline TextBox reflows at the new padded width and
  scrolls its focused caret into view. It does not change authored padding, resize the owner or automatically
  rearrange custom controls that ignore padded bounds. Choose the physical inset for the
  active direction. Use a new registration to change placement or reservation.

### Lifetime and event order

Registration precedes content ParentChanged and owner ControlAdded. Removal retires
the key and handle first, then detaches content, raises ControlRemoved and updates the
reservation. Focus returns to the selectable owner if the removed subtree held focus
and a callback did not select another target. The default ControlRemoved implementation
runs all decoration removal observers before propagating failures. A failed
attachment removes only its own registration, so a callback can reuse the key safely.

Use `marker.Dispose()`, `alias.Adorners.Remove(marker)` or `alias.Adorners.Remove("required")`
to detach. A stale or foreign handle cannot remove a replacement. Dispose or reuse the
returned visual yourself. To reset everything, remove each registration you own. Hiding
an ancestor suppresses painting and input while preserving registrations. Moving the owner
between tabs or windows carries its decorations with it. The old tree relinquishes focus
and capture. Owner disposal and item-container recycling retire and dispose attached content.
Remove a decoration before moving its content elsewhere.

### Scope and qualification

The layer is code-only. Designer generation and preview do not serialize registrations,
placement arguments, callbacks or handles. Supported ordinary owner properties such as
Size and Padding remain independent. Use managed surfaces. NativeViewHost owners and
native content are rejected, including later insertion of a branch containing a
native view into an attached decoration. Do not overlap a separate native island. A custom accessible peer that replaces child enumeration must preserve
the base enumeration to expose interactive decorations.

Windows coverage uses the Gallery on an owned HWND with injected 96 and 216 DPI and an
external UI Automation client. This does not simulate moving a physical monitor. The
experimental managed Android check uses AndroidWindowImpl with density 2.25, text scale
1.5, theme changes, touch and an accessibility action. Physical devices, TalkBack and
manual monitor transitions require separate checks.

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Adorners` | `AdornerLayer` | Empty on first access | Named runtime decorations local to this owner. |
| `Dock` | `DockStyle` | None | How the control consumes its parent's layout area. |
| `Visible` | `bool` | Effective host/ancestor state | Combines local visibility with host and ancestor visibility. |
| `TabStop` | `bool` | true | Allows tab traversal when the control can receive focus. |

## Methods and behavior

Use Controls.Add to attach children. Batch sibling changes with SuspendLayout and ResumeLayout. Invalidate schedules repaint, separate from performing layout.

## Events

Layout observes layout passes. ParentChanged is raised once per actual reassignment. Do not mutate the tree from a background thread.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

A generic container has no button or edit semantics. Use the appropriate role or a built-in control for actionable children.

## Related guides and API

- [Control fundamentals](control-fundamentals.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [API reference](<xref:ModernFormsNext.Control>)
