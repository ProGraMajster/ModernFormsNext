# Experimental Windows animation frame source

[Issue #338](https://github.com/ProGraMajster/ModernFormsNext/issues/338) tracks
frame pacing and render scheduling. This experiment drives the existing
`IPlatformAnimationFrameSource` contract. The shared `AnimationScheduler` retains
its elapsed-time clock, lifecycle policy, animation evaluation and invalidation.
The Windows dispatcher and its timers keep their existing behavior.

To try the prototype, set `ModernFormsNext.Windows.ExperimentalNativeAnimationClock`
through `AppContext.SetSwitch` before framework initialization. The inactive
default continues to use the established scheduler fallback.

## Candidate signals

| Mechanism | Evidence or constraint |
| --- | --- |
| Dispatcher or thread-pool timer | The scheduler fallback is available without a display. The collection clock benchmark compares the dispatcher timer separately from native paint dispatch. |
| DXGI output vblank | The CollectionView clock observed approximately 6.94 ms between signals on the 144 Hz station. The blocking native call runs on a dedicated worker and follows the selected output. |
| DWM composition timing or DwmFlush | These are compositor boundaries. Measure them under the same workload before choosing them as an alternative. |
| DXGI swap-chain waitable object | Provides per-chain backpressure where the renderer owns a suitably created swap chain. Software, WGL and the ANGLE-owned chain require independent feasibility work. |

The prototype selects the foreground window's output when that window belongs to
the framework process. It reevaluates that selection for each request and
releases the previous output on a worker-side handoff. A remote session, a minimized or external foreground window, or an output
acquisition or wait failure uses a timed fallback while there is scheduler
demand. A one-shot watchdog can deliver fallback after 125 ms without native
progress, even while the DXGI thread is blocked. Fallback uses a 16 ms interval.
Output failure permits a retry after 250 ms, or sooner on a monitor handoff.
The clock rejects a burst only after three consecutive sub-millisecond returns
with individual waits below 0.1 ms. An isolated short native wait still delivers
its signal.

A worker stops requesting frames when demand ends. One delivery owns the UI
backpressure slot until the callback returns. An aborted or undelivered
DispatcherOperation releases its slot and schedules a delayed retry. A queued
delivery from an old generation is discarded. If the UI dispatcher is blocked,
the clock does not post a second job while the first is outstanding.

The clock remains process-wide. Multiple windows share the selected foreground
output and scheduler tick. Independent pacing of moving windows on monitors
with different refresh rates requires a separate renderer-level policy and
measurements. The worker never waits for DXGI on the UI thread, including during
shutdown. An outstanding native wait owns its COM reference until the call
returns or the process exits. The watchdog never creates a replacement worker.

## Qualification

The worker tests cover start/update, one outstanding delivery, idle, stale
delivery, output rebinding, open and wait failures, fallback during a stalled
wait, stop/restart/dispose during that wait, canceled or lost dispatcher
delivery, and detection of a just-in-time vblank. Hardware
qualification remains open for refresh modes 60, 75, 120, 144, 165, 240 Hz and
above, DPI and output changes, multiwindow and mixed-refresh monitors,
minimize/restore, remote sessions, device removal, suspended sessions and
worker shutdown with an outstanding wait. Check missed signals, compositor
presentation, idle CPU, and fallback latency alongside visual correctness. The
DXGI wait timestamps are scheduling evidence. PresentMon observes presentation
at a different boundary.

Microsoft references include [DXGI output vblank](https://learn.microsoft.com/en-us/windows/win32/api/dxgi/nf-dxgi-idxgioutput-waitforvblank),
[DWM composition timing](https://learn.microsoft.com/en-us/windows/win32/dwm/frametiming-ovw),
and [swap-chain latency wait handles](https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_3/nf-dxgi1_3-idxgiswapchain2-getframelatencywaitableobject).
