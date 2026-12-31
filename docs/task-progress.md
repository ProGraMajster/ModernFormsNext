# Reporting task progress

Use `ModernFormsNext.Progress.TaskProgressModel` to answer two different questions.
How much of a pipeline has been processed? Which tasks actually succeeded?
You can use it from a console process, a worker or a UI application. It has no
window, dispatcher, renderer, scheduler or platform dependency of its own.
The caller starts work, owns tokens, decides when to pause or retry, and reports
what happened. Reporting changes no control, layout, style or accessibility state.

## A sync, download and save pipeline

The following .NET 10 console example references ModernFormsNext. Each download
gets its own reporter. The same reporters work when the downloads run in parallel.
Two errors finish their shares without claiming that all bytes arrived.

```csharp
using System;
using ModernFormsNext.Progress;
using static ModernFormsNext.Progress.TaskProgressState;

using var model = new TaskProgressModel();
var sync = model.Add("sync", 30);
var downloads = model.Add("downloads", 50, group: true);
var save = model.Add("save", 20);
model.TryReport(sync, new(1, 1, Succeeded));
model.TryReport(save, new(0, 1));
for (int i = 0; i < 10; i++)
{
    var file = model.Add($"file-{i}", parent: downloads);
    IProgress<TaskProgressReport> progress = model.CreateReporter(file);
    progress.Report(i < 8 ? new(100, 100, Succeeded) : new(12, State: Failed));
}

var snapshot = model.Snapshot;
var results = snapshot.Nodes["downloads"];
Console.WriteLine($"{results.Processed} processed, {results.Succeeded} successful, {results.Failed} failed");
Console.WriteLine($"{Math.Round(snapshot.Root.Fraction!.Value * 100)}% processed");
model.TryReport(save, new(1, 1, Succeeded));
Console.WriteLine($"{model.Snapshot.Root.Processed} processed including sync and save");
```

This prints 10 processed, 8 successful, 2 failed, then 80% processed and
finally 12 processed including sync and save. Success counts refer to the
current attempts. A task that measured 12 units before failing retains 12
and an unknown total. A failure contributes one processed outcome.

## Identity and discovery

The root is an empty group with ID `""`. Use nonblank, ordinal case-sensitive
IDs unique within one model. Use opaque IDs if names could expose private data.
Capture a `TaskProgressAttempt` from the model or a snapshot. Its ID and
generation are readable metadata. Equality and hashing also use a private
marker unique to that issued attempt. Copies compare equal. A second model
with the same IDs and generations issues distinct attempts, including for
its root. The marker holds no reference to the model. Persist IDs for display
or correlation only. Reconstructing a token from stored fields is unsupported.

A foreign, stale or default attempt cannot publish a change. `TryReport`
returns false. `Retry`, `CreateReporter` and `Add` with such a parent throw
`ArgumentException`. A reporter created by a different model still targets
its original model. A leaf has a state. A group has a null state and can only
aggregate children. Give a group's own work a separate child. Topology is
append-only, so cycles, reparenting and ID reuse are impossible. Child order
is discovery order. Discover work under any current group, even after the
existing children finish. Supply the captured parent attempt when discovery
itself can finish late. Omitting it always targets the current root.

Each addition publishes the updated tree in one version. Adding five more
downloads to ten completed downloads leaves their ten outcomes intact.
Until their totals are known the download fraction is unknown, with a known
contribution of 10/15. Reporting zero of a known total for all five makes
10/15 determinate. Adding work, correcting a total or retrying can lower progress.

## Weight and units

Each sibling set normalizes its own weights. Multiply a child's processed
fraction by its weight divided by the sum of sibling weights, then add these
contributions. For example, a half-finished leaf with weight 1 next to a leaf
of weight 3 contributes 1/8 within its group. If the group has half the
pipeline weight, that leaf contributes 1/16 overall. Units can differ between
leaves. The model never sums unrelated byte, file or step counts.

- Weights default to one and must be finite and nonnegative. A zero-weight
  task still appears in all outcome counts, including errors. It cannot make
  an otherwise determinate parent unknown. An empty or all-zero group has a
  null fraction and zero known contribution.
- A positive-weight child with an unresolved fraction makes its parent
  unresolved, recursively. Read `KnownFraction` for a lower bound with unknown
  shares set to zero, including within nested groups. No weight is redistributed.
- Running and paused fractions are completed units divided by a known total.
  Reaching the total never reports success automatically. A successful or failed
  leaf contributes one even with an unknown total. Cancellation keeps the
  measured ratio, or null if the total is unknown. A canceled leaf at 5 of 5
  contributes one. Even a fully filled group can have zero processed outcomes
  if every operation was canceled at its measured total. Use outcome counts
  and states to decide whether work is terminal.
- Fractions use double precision. Power-of-two scaling keeps finite weights
  from overflowing the sum. Tiny shares may round away but remain relevant to
  determinacy. Unit counters are nonnegative signed 64-bit integers. Totals
  must be positive and cover the measurement. Omit a total to keep the previous
  value. A new attempt resets it to unknown. Invalid current values throw
  before publication. Version and generation increments are checked.

## Reports, cancellation and retry

Report absolute measurements, never increments. A fresh leaf is pending.
Report running to start or resume, paused to acknowledge a pause, or a
terminal outcome directly. A pause records state and does not suspend a
thread. A cancellation request latches until retry. Work may still succeed
or fail. Report canceled only on confirmation. Canceled leaves count separately
from processed leaves. Success, failure and cancellation close that generation.

`TryReport` returns false for stale or terminal attempts, duplicate reports,
decreasing measurements and missing or group targets. For concurrent equal
measurements the last accepted state wins until a terminal transition wins.
Serialize reports at the source if equal measurements have a required order.
The reporter forwards synchronously, ignores false and propagates exceptions.

This separate console example shows a late callback after a subtree retry.

```csharp
using System;
using ModernFormsNext.Progress;
using static ModernFormsNext.Progress.TaskProgressState;

using var model = new TaskProgressModel();
var batch = model.Add("batch", group: true);
var file = model.Add("file", parent: batch);
var original = model.CreateReporter(file);
original.Report(new(3, 10, Paused, CancellationRequested: true));
original.Report(new(3, State: Canceled));
model.Retry(batch);
var fresh = model.Snapshot.Nodes["file"].Attempt;
original.Report(new(10, 10, Succeeded));
Console.WriteLine(model.Snapshot.Nodes["file"].State); // Pending
model.CreateReporter(fresh).Report(new(10, 10, Succeeded));
Console.WriteLine(model.Snapshot.Root.Succeeded); // 1
```

Retrying any current node, even during work, resets the entire subtree in one
publication. IDs, weights, child order and siblings survive. Each affected
generation advances independently. Capture replacement attempts from a fresh
snapshot before starting new work. Never look up the latest attempt in an old
callback. Stale explicit retry or parent arguments throw.

## Notifications and lifetime

Read `Snapshot` once per decision. Each immutable view contains every node
and aggregate from one atomic change, a strictly increasing version and a
monotonic stopwatch timestamp. Use `Stopwatch.GetElapsedTime` for intervals.
Versions break timestamp ties. A snapshot retained by a consumer never changes.

One publisher calls `Changed` handlers in subscription order outside the mutation
lock. It captures the current subscribers and snapshot for each pass. Other
publishers and reentrant handlers can update the model without waiting for
callbacks. Only the latest version waits for the next pass. Versions can skip.
There is no replay or event history. Keep handlers short and avoid unconditional
feedback loops. One slow handler delays the draining caller. A throwing handler
does not roll back the change or suppress later handlers. After draining, the
first original exception is rethrown with its stack on the draining caller.
Later exceptions are discarded. A concurrent publisher may already have returned.
Read the current snapshot before deciding how to recover.

For a UI consumer, post a coalesced refresh through the existing WindowKit
`Dispatcher.UIThread.Post`. Check the target lifetime on that dispatcher and
read the latest snapshot there. Map a known fraction to the existing
[ProgressBar](controls/progress-bar.md) range and put outcome counts in a label.
For unknown progress show a status label and avoid inventing a percentage.
Changing the model alone never touches the UI or creates a synchronization context.

Unsubscribe when detaching. A pass already in progress retains its subscriber
list. Dispose the model when finished. Disposal drops subscriptions and pending
delivery without waiting for an already admitted callback. It is safe within
a callback. Any UI work already posted needs its own lifetime check. Late
reports are ignored and the last snapshot remains readable. Release reporters
to release their reference to the model.

## Update cost

The model stores the current tree and no historical samples. Child IDs use
an immutable list in discovery order. Each group stores a balanced tree of
partial sums and outcome counts. Discovery and reporting replace one path
through that tree, logarithmic in the number of siblings at each ancestor.
Each changed node also needs a persistent dictionary update. Unchanged
branches are shared. Retry visits the affected subtree to replace all its
attempts and clear its partial sums. Retained snapshots keep their own paths
alive until consumers release them.

The extra partial sums trade memory for shorter updates in wide groups.
Each accepted measurement creates a new version even if notification is
coalesced. Batch high-frequency byte measurements at the source. For a
repeatable workload, discover 10,000 files with weights cycling from 1 to 5,
report 1 of 2 for each, then 2 of 2 with success. Compare a single group
with 100 groups of 100. Measure discovery and each reporting pass separately
and release prior snapshots before measuring retained memory.
