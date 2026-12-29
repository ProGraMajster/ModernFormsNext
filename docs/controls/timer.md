# Timer

Runs periodic UI-dispatcher callbacks. Use it to refresh a small visual status without moving control access to a worker thread.

Type `ModernFormsNext.Timer` in the `ModernFormsNext` assembly and NuGet package.
Inherits `Component`.

Each example is a continuation of the previous one in a method on the UI
thread, with an existing `Form form`. See [example setup](control-fundamentals.md#example-setup)
for imports, ownership and startup.

## Quick start

```csharp
var control = new ModernFormsNext.Timer();
form.Disposed += (_, _) => control.Dispose();
```

## Configuration example

```csharp
control.Interval = 1000;
```

## Interaction example

```csharp
bool failFirstTick = true;
control.Tick += (_, _) =>
{
    if (failFirstTick)
    {
        failFirstTick = false;
        form.Text = "Refresh failed. Click Retry.";
        throw new InvalidOperationException("Simulated refresh failure");
    }

    form.Text = DateTime.Now.ToShortTimeString();
};
var retry = new Button { Text = "Retry", Width = 100, Height = 32 };
form.Controls.Add(retry);
retry.Click += (_, _) => control.Start();
control.Start();
```

## Properties

| Property | C# type | Initial value | Description |
| --- | --- | --- | --- |
| `Enabled` | `bool` | false | Whether the timer is running. |
| `Interval` | `int` | 100 | Milliseconds between requested ticks. |

## Methods and behavior

Use `Start()` on the UI thread to request the first tick. Calling it while enabled does nothing.
`Stop()` cancels a pending tick without interrupting the current handler. Dispose the timer with
its form or component container. Changing the interval (1 through `int.MaxValue` milliseconds)
updates a waiting deadline. A successful tick schedules the next interval after handlers return.

## Events

The dispatcher calls `Tick` handlers synchronously in subscription order on the UI thread.
Keep them short. A busy dispatcher can delay a tick. The timer itself does no layout or painting.

In the example, the first exception skips later handlers and stops the timer (`Enabled == false`).
Click Retry to restart it. After one second the title begins showing the time. The exception
goes to the dispatcher operation, whose task the timer does not expose. Catch recoverable errors
inside the handler to report them or keep ticking. This policy covers synchronous exceptions only.

The underlying `ModernFormsNext.WindowKit.Threading.DispatcherTimer` follows the same rule
(`IsEnabled == false` after failure). Calling `Start()` alone inside a tick is still a no-op.
Calling `Stop()` then `Start()` explicitly schedules a replacement that survives the old tick's
failure. `DispatcherTimer.Run` ends on failure or a false result. `RunOnce` runs at most once,
even on failure. Dispose either helper's return value to cancel pending work.

## Platform support

The control logic and managed rendering are shared. Windows is the primary runtime. Android support is experimental. The platform matrix lists the qualified host, input and accessibility scenarios.
See the [platform matrix](../platforms/android.md) for Android release evidence.

## Designer support

Use supported component tray metadata when available. Configure runtime data, handlers and resources in code.
See the [Visual Studio host guide](../visual-studio-designer-host.md).

## Accessibility and practical considerations

Use measured elapsed time when needed. Do not flash or overwrite important accessible status with frequent updates.

## Related guides and API

- [Control fundamentals](control-fundamentals.md) and [shared accessibility](../accessibility/semantic-model.md)
- [API reference](<xref:ModernFormsNext.Timer>)
