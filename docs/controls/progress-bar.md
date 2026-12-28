# ProgressBar

Displays determinate progress in a bounded range. Update it from completed work measured by your application.

Type `ModernFormsNext.ProgressBar` in the `ModernFormsNext` assembly and NuGet package.
Inherits [`Control`](control.md).

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = form.Controls.Add(new ProgressBar());
```

## Configuration example

```csharp
control.Maximum = 4;
control.Step = 1;
```

## Interaction example

```csharp
var next = form.Controls.Add(new Button { Text = "Complete item" });
next.Click += (_, _) => control.Increment();
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Minimum` | `int` | 0 | Beginning of the range. |
| `Maximum` | `int` | 100 | End of the range. |
| `Value` | `int` | 0 | Current progress. |
| `Step` | `int` | 10 | Increment for step-based work. |

## Methods and behavior

Call `Increment()` or `Increment(null)` to use `Step`. An explicit signed
amount overrides the step. Negative amounts move backward. The sum is
clamped to the inclusive range even when it exceeds `int.MaxValue`.

```csharp
using var largeJob = new ProgressBar
{
    Maximum = int.MaxValue,
    Value = int.MaxValue - 1
};
largeJob.Increment(10); // Value is int.MaxValue.
largeJob.Increment();   // Already at the maximum, so nothing changes.
```

Both bounds must be nonnegative. Moving one bound past the other moves
the other bound with it and keeps the current value in range. Assigning
an out-of-range `Value` directly or setting a negative bound throws
`ArgumentOutOfRangeException`. Marshal updates to the UI thread.

## Events

When an increment or direct assignment changes `Value`, the control stores the result, invalidates painting and sends one accessibility `ValueChange` notification. An unchanged value sends none.

The application owns progress notifications and moves the bar in response to those notifications. There is no ProgressBar-specific completion event.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Built-in data preview can use supported serializable properties. Wire application event handling and runtime state in code. Toolbox presence and editability follow the type and property metadata.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Provide a readable status description, particularly for work that can complete or fail without focus changing.

## Related guides and API

- [Control fundamentals](control-fundamentals.md)
- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [ControlGallery example](https://github.com/ProGraMajster/ModernFormsNext/blob/master/samples/ControlGallery/Panels/ProgressBarPanel.cs)
- [API reference](<xref:ModernFormsNext.ProgressBar>)
