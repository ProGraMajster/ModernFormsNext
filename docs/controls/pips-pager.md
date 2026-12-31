# PipsPager

Show the current page of a short album or jump through a long sequence with a moving window of indicators.

Type `ModernFormsNext.PipsPager` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

These examples continue in one UI-thread method with an existing `Form form`.
See [example setup](control-fundamentals.md#example-setup).

## Quick start

```csharp
var pager = form.Controls.Add(new PipsPager {
    Dock = DockStyle.Bottom, Height = 56, PageCount = 10000,
    SelectedIndex = 4999, AccessibleName = "Choose a photo"
});
```

## Configuration example

```csharp
pager.MaxVisibleIndicators = 5;
pager.PreviousButton = pager.NextButton = PipButtonPolicy.Always;
pager.SelectedIndicatorShape = PipShape.Diamond;
pager.SelectedIndicatorSize = 18;
pager.IndicatorBrush = new SolidColorBrush(Color.SlateGray);
```

## Interaction example

```csharp
var photos = form.Controls.Add(new CarouselView {
    Dock = DockStyle.Fill, ShowNavigationButtons = true,
    ItemsSource = new[] { "Dawn", "Valley", "Lake", "Ridge", "Dusk" }
});
pager.BringToFront();
pager.SelectedIndexChanged += (_, _) => form.Text =
    pager.SelectedIndex < 0 ? "No photo" : $"Photo {pager.SelectedIndex + 1} of {pager.PageCount}";
pager.Carousel = photos;
pager.MoveNext();
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `PageCount` | int | 0 | Standalone count from 0 through Int32.MaxValue. Read-only while bound. |
| `SelectedIndex` | int | -1 | Zero-based page or -1 for none. Set the count first. |
| `Carousel` | CarouselView? | null | Borrowed source of count and selection. |
| `MaxVisibleIndicators` | int | 7 | Window cap from 1 to 64. |
| `Orientation` | Orientation | Horizontal | Horizontal follows inherited RightToLeft. Vertical runs downward. |
| `Wrap` | bool | false | Wrap pager steps only. |
| `PreviousButton` | PipButtonPolicy | Hidden | Auto hides an unavailable move. Always keeps a disabled boundary arrow. |
| `NextButton` | PipButtonPolicy | Hidden | Same policy for forward movement. |
| `Spacing` | int | 8 | Gap from 0 to 64 logical pixels. |
| `IndicatorSize` | int | 8 | Normal side from 1 to 44 logical pixels. |
| `SelectedIndicatorSize` | int | 14 | Selected side in the same range. |
| `IndicatorShape` | PipShape | Circle | Circle, Square or Diamond. |
| `SelectedIndicatorShape` | PipShape | Circle | Independent selected geometry. |
| `IndicatorBrush` | Brush? | null | Borrowed normal fill. Null uses the theme foreground. |
| `SelectedIndicatorBrush` | Brush? | null | Borrowed selected fill. Null uses the accent. |
| `IndicatorPresenter` | Func&lt;int, bool, PipAppearance&gt;? | null | Optional per-visible-page appearance selector. |

## Methods and behavior

MoveNext selects the first page from no selection. MovePrevious then stops at zero unless wrapping is enabled. Both return false for unavailable moves. A standalone shrink clamps to the last page and zero clears selection. Invalid sizes, counts, indices and enum values throw ArgumentOutOfRangeException. Setting a bound count throws InvalidOperationException.

Binding reads the carousel's existing selection and item count. Change its source in one place. Insertions and removals follow the carousel's occurrence mapping. Removing the selected occurrence or calling RefreshItems can leave no page selected. A nonempty replacement normally selects page zero. Setting Carousel to null preserves the current snapshot. Disposing the carousel clears the bound pager. Disposing the pager releases subscriptions and leaves the carousel usable.

The control paints only the visible window. For example, to make alternate pages square without changing the tap area, set a runtime selector.

```csharp
pager.IndicatorPresenter = (page, selected) => new PipAppearance(
    page % 2 == 0 ? PipShape.Square : PipShape.Circle, selected ? 18 : 8, null);
```

Keep selectors inexpensive and free of side effects. The pager resolves the entire window before painting an indicator. A callback that redirects the page or changes the bounds abandons that frame and requests a repaint. Callback sizes are clamped. Invalidate after changing a brush used only by a selector. Reset the selector to null to use the ordinary brushes again.

## Events

SelectedIndexChanged runs synchronously on the UI thread after an observed index change. A new request from a callback wins. Reassigning the same page and count-only changes produce no selection event. The pager does not echo carousel notifications back as requests.

## Input and peer lifetime

A press belongs to the page under the original pointer. If the selection, source, axis, reading direction or geometry changes before release, the pager cancels that action. A fresh press uses the new layout.

The pager retires a page peer as soon as it leaves the visible window. Bringing the page back creates a new peer. Rebinding, resetting or editing the carousel source retires the entire bounded set because the same numeric position can now identify a different item. This also applies to a same-count replacement. Reacquire children after a structure notification. When selection changes, structure notification precedes the selection notification.

## Platform support

Shared Skia rendering and input run on Windows and experimental Android. See the [platform matrix](../platforms/android.md). The Gallery uses original synthetic landscapes. Managed host tests do not establish physical device behavior.

## Designer support

Edit count, orientation, wrap, arrow policies, sizes, shapes, spacing and the window cap as scalars. Supply the selected index, carousel, brushes and presenter at runtime.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Give the pager an accessible name. Each visible page exposes its one-based position and full logical count, even at page 10,000. Tab to the pager, use Home or End, then the axis arrows. Horizontal RTL reverses the visual arrows. Tap a target to select directly. Targets use 44 logical pixels. When space runs out, the pager drops arrows before the last page target and clips that target to the viewport. Allow 356 by 44 logical pixels for seven default targets. Carousel swipes still snap immediately and never wrap.

## Related guides and API

- [CarouselView](carousel-view.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/develop/2.0.0/samples/ControlGallery/Panels/PipsPagerPanel.cs)
- [API reference](<xref:ModernFormsNext.PipsPager>)
