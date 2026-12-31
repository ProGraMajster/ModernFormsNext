# SemanticZoom

Switch between records and their index. A contacts application can show names, open
a grid of letters, then jump to the first contact under a chosen letter.

Type `ModernFormsNext.SemanticZoom` in the `ModernFormsNext` assembly and NuGet package.
Inherits `Control`.

## Quick start

In a UI-thread method with a `Form form`, create both indexed sources. The
following blocks continue in the same method.

```csharp
var zoom = form.Controls.Add(new SemanticZoom { Dock = DockStyle.Fill });
var people = new[] { "Ada", "Alice", "Ben" };
var letters = new[] { 'A', 'B' };
zoom.Detail.ItemsSource = people;
zoom.Overview.ItemsSource = letters;
zoom.Detail.SelectedIndex = 1;
```

## Configuration example

Map stable keys to an index and its expected key. A group may point to a
preferred member, such as the last visited record. This example uses the first.

```csharp
zoom.Overview.ItemsLayout = ItemsLayout.Wrap;
zoom.Overview.ItemSize = new Size(72, 48);
zoom.TransitionDuration = 140;
zoom.DetailButtonText = "Szczegóły";
zoom.OverviewButtonText = "Przegląd";
zoom.SetMapping<string, char>(i => people[i], i => letters[i],
    (name, token) => new(new SemanticZoomTarget<char>(name[0] - 'A', name[0])),
    (letter, token) => new(letter switch
    {
        'A' => new SemanticZoomTarget<string>(0, "Ada"),
        'B' => new SemanticZoomTarget<string>(2, "Ben"),
        _ => (SemanticZoomTarget<string>?)null
    }));
```

## Interaction example

```csharp
zoom.ViewChanging += (_, e) => e.Cancel = zoom.Detail.ItemCount == 0;
zoom.ViewChanged += (_, _) => form.Text = zoom.ActiveView.ToString();
if (await zoom.ChangeViewAsync(SemanticZoomView.Overview))
    zoom.Overview.SelectedIndex = 1; // Invoke B to return to Ben.
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Detail` | CollectionView | empty | Owned records slot. |
| `Overview` | CollectionView | empty | Owned index slot with an independent template. |
| `DetailButtonText` | string | Detail | Caption and accessible name of the detail button. |
| `OverviewButtonText` | string | Overview | Caption and accessible name of the overview button. |
| `DefaultView` | SemanticZoomView | Detail | Setting this resets the presentation without mapping or focus transfer. |
| `ActiveView` | SemanticZoomView | Detail | Committed surface during and after a lookup. |
| `TransitionDuration` | int | 0 | Incoming fade in milliseconds, 0 through 2000. Reduced motion skips the fade. |

## Methods and behavior

Call `ChangeViewAsync` on the UI thread. Selection supplies the source key, falling
back to the first item. Without mapping the destination restores its own selection
or first row. Each view owns its scroll offset. The destination uses
`ScrollToItem` to reveal the requested occurrence before focus moves. Both
views use the existing bounded recycler. Supply constant-time key lookups and
an application index for large sources.

Resolvers may await asynchronous index readiness. To load an unbound overview
return a target with `InitialSource` set to the newly loaded list. The control
binds it on the UI dispatcher before reading the destination key. In this case
read the group key from `zoom.Overview.ItemsSource`. An already bound view
rejects an initial source. A bound list remains available after a key mismatch.
Keep all collection access on the UI thread and use cancellation-aware I/O.

Return null for an empty, collapsed or filtered group. Missing keys, out-of-range
indices, stale results and cancellation return false. A later request, even one
for the active view, supersedes an earlier request. Replacing a source or
notifying an indexed change retires pending work. After changing a plain list
call its view's `RefreshItems()`. Call `InvalidateMapping()` when a filter
changes without a source notification. Callback errors fault the returned task.
Input-triggered errors reach the dispatcher.

## Events

`ViewChanging` runs before lookup and can veto the change. Selection observers
see the new active surface. `ViewChanged` follows focus transfer for the current
request. An observer may supersede pending notifications. Hiding, disabling,
reparenting or disposing the host retires the pending request.

A failed reveal restores the hidden scroll offset while the same source and
presentation remain current. Once visibility and selection commit, an observer
failure leaves that state in place. The host completes independent pointer,
visibility, layout, selection and focus cleanup, then propagates the first
callback error. An earlier failure suppresses the final `ViewChanged` event.
A nested switch takes ownership even when it returns to the same view.
A throwing cancellation observer cannot prevent the default-view reset or
the host's own disposal and fade cleanup.

## Platform support

Windows is primary. Android is experimental. Both support the buttons, touch,
keyboard and logical item actions without a pinch gesture. See the
[Android validation guide](../platforms/android.md).

## Designer support

Configure the default view, duration and button captions in the property grid.
You can also update the captions on the UI thread when the language changes.
Each button uses its text as its accessible name. The keyboard shortcuts stay
the same. Null throws `ArgumentNullException`. Empty or whitespace-only text
throws `ArgumentException`. Either error leaves the previous caption intact.

Construction
creates both owned slots. Keep their parent, layout, visibility and opacity
under the host's control. Assign the borrowed sources, templates and mapping
callbacks at runtime. The Designer does not serialize or execute them.

## Accessibility and practical considerations

Only the active collection and both action buttons appear under the host.
A hidden or sensitive ancestor also blocks retained item and button actions.
Ctrl+PageUp opens the overview. Ctrl+PageDown returns to detail. Enter, Space,
a tap or the Invoke action on a group opens its mapped record. Provide
accessible names in custom templates. Keep the item height large enough for
the configured text scale.

## Related guides and API

- [CollectionView](collection-view.md)
- [ControlGallery contacts and archive](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/SemanticZoomPanel.cs)
- [API reference](<xref:ModernFormsNext.SemanticZoom>)
