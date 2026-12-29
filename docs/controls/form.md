# Form

Owns a top-level window, child controls, lifecycle events and dialog state. Windows is the primary host. The Android host is bounded by the Activity model.

Type `ModernFormsNext.Form` in the `ModernFormsNext` assembly and NuGet package.
Inherits `WindowBase`.

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = new Form { Text = "Reports", ClientSize = new Size(420, 240) };
```

## Configuration example

```csharp
control.Controls.Add(new Label { Text = "Latest reports" });
```

## Interaction example

```csharp
control.Closing += (_, _) => System.Diagnostics.Debug.WriteLine("Closing reports");
control.Show();
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `UseSystemDecorations` | `bool` | false | Chooses native or managed decoration. |
| `WindowState` | `FormWindowState` | Normal | Current window state. |
| `DialogResult` | `DialogResult` | None | Result for a modal form. |

## Methods and behavior

Show() displays a modeless form. ShowDialog(owner) returns an asynchronous modal result. Close() requests the normal closing lifecycle.

## Events

Load, Shown, Closing and WindowStateChanged report stages on the UI thread. Keep closing handlers short and dispose resources the form owns.

### Observe open forms

Use the existing `Application.OpenForms` collection to follow membership on
the UI thread. This diagnostic logs the initial snapshot and changes until
the reports window closes. The application retains subscribers, so detach
when the tool closes.

```csharp
var open = Application.OpenForms;
void LogChange(object? sender, FormMembershipChangedEventArgs e)
{
    Console.WriteLine($"{e.Change} {e.Form.Name} ({open.Count} open)");
}

open.MembershipChanged += LogChange;
control.Closed += (_, _) => open.MembershipChanged -= LogChange;
foreach (Form current in open)
    Console.WriteLine($"Already open: {current.Text}");

using var preview = new Form { Name = "Preview", Text = "Print preview" };
preview.Show();
preview.Hide();
preview.Show();
preview.Close();
```

The preview produces one `Added` and one `Removed`. Modeless forms and
owned dialogs join after successful native display, before the initial
`Shown`. A canceled close keeps membership. Accepted closure removes the
entry before disposing the backend. A native close also removes it once.
Use `Close()` to request closure. Direct managed `Dispose()` alone does
not unregister a live backend window. Popups never join. Visibility,
activation, movement, resizing and Android Activity replacement with the
same logical form do not change membership.

Each change captures its subscribers and is delivered outside the lock.
A handler may show another form or close the one just added. That operation
commits immediately, including any required cleanup. Its notification
waits until all subscribers to the current change finish. Nested `Shown`
or `Closed` callbacks can therefore precede the queued notification.
Closing during the initial addition suppresses a stale `Shown`. Each
enumerator captures a fresh snapshot, so a later handler can receive
`Added` for a form that has already left the collection.

Observers should handle their own errors. Delivery continues after an
exception. The outermost operation reports a single failure directly or
multiple failures together in an `AggregateException`. A modeless addition
stays committed. If immediate delivery fails during `ShowDialog`, the
failed modal display is retired and the owner restored before propagation.
A queued failure reaches the outer operation, not a nested call that already
returned. Removal failures do not skip backend, dialog or lifetime cleanup.

## Platform support

Windows is the primary runtime. On experimental Android, window and popup behavior requires the bounded Activity/Form host where applicable. A standalone shared surface does not provide independent desktop windows.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Use the matching Designer item template as a design root. The standard VSIX previews its saved document and supported properties. Application behavior remains in your code.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Check native activation, role and focus across runtime boundaries. Android has no independent desktop-style multi-window support.

## Related guides and API

- [Android windowing](../android-windowing.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [API reference](<xref:ModernFormsNext.Form>)
