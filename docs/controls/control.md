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

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Dock` | `DockStyle` | None | How the control consumes its parent's layout area. |
| `Visible` | `bool` | Effective host/ancestor state | Combines local visibility with host and ancestor visibility. |
| `TabStop` | `bool` | true | Allows tab traversal when the control can receive focus. |

## Methods and behavior

Use Controls.Add to attach children. Batch sibling changes with SuspendLayout and ResumeLayout. Invalidate schedules repaint, separate from performing layout.

### Query an authored subtree

Import `ModernFormsNext.Navigation` in the file containing the examples.
Start with an application control, such as a panel added to `form.Controls`.
A form is a window. Use `FindForm()` to find it. Its internal client area
never appears as an ancestor. To search a whole form, start each subtree
with `includeSelf: true` so a button added directly to the form also matches.

```csharp
var panel = form.Controls.Add(new Panel());
var save = panel.Controls.Add(new Button { Text = "Save" });
var match = panel.FirstDescendant<Button>(button => button.Text == "Save");
var owner = save.ClosestAncestor<Panel>();
var buttons = panel.Descendants<Button>();
panel.Controls.Remove(save);
// The query now has no matches. The detached button has no parent.
bool detached = !buttons.Any() && save.ClosestAncestor() is null;
panel.Controls.Add(save);
bool reattached = buttons.Single() == save;
var allButtons = form.Controls.SelectMany(root => root.Descendants<Button>(includeSelf: true));
```

Add `using System.Linq;` for `Any`, `Single` and `SelectMany`. The same extensions work on
runtime controls created by Designer code, TestHost, Windows and Android.
They inspect the managed tree on its owning UI thread. They do not create
handles, request layout, paint, change focus, raise events or take ownership.

- `Children<T>()` visits direct authored children from index zero, back to front.
  `Descendants<T>()` uses depth-first pre-order in that sibling order. It walks
  through nonmatching containers, including hidden and disabled ones.
  `FirstDescendant<T>()` stops at the first match. Both descendant methods
  skip the root unless `includeSelf: true` is supplied and the root matches.
- `Ancestors<T>()` starts at the parent. `ClosestAncestor<T>()` returns the
  nearest match. Omit the type argument to inspect controls dynamically.
  Both lookups accept an optional predicate (null accepts all type matches)
  and return null on a miss. A null receiver throws `ArgumentNullException`
  immediately. Queries stop at implicit chrome, framework host roots and
  disposing or disposed controls. Such a receiver yields no matches.
- Enumeration is lazy. Reusing the sequence follows current relationships,
  including after reparenting. Finish iterating before changing the tree.
  Modifying an active authored list invalidates its enumerator and advancing
  it throws `InvalidOperationException`. Lists not yet entered and the next
  parent link are read live. A completed level is never checked again.
  To remove multiple matches, materialize them first with `ToArray()`.
  Executing a lookup or advancing a sequence off the UI thread throws
  `InvalidOperationException`.
- Traversal uses an iterative cursor. Only levels with outstanding siblings
  need stack storage. Neither lookups nor enumeration copy the tree.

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
