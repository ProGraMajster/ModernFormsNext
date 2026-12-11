# S03 binding cost baseline

This fixture uses the existing Binding, BindingContext, notification and
two-way update paths. It attaches ordinary Labels to an offscreen control
surface. It does not create a platform window or render the control tree.

Run Release in a fresh process for each receipt.

```powershell
dotnet run -c Release --project scripts/tests/fixtures/BindingBaseline -- artifacts/binding-baseline-01.jsonl
```

The first-binding interval begins after fixture and surface setup. Activation
includes creating and attaching 10,000 controls and their source models.
The subsequent intervals verify real source notifications, target edits and
1,000 rebindings of an already-created control, including notification
isolation after source replacement. All measured paths validate their output.

A separate microbenchmark compares a cached PropertyDescriptor read with a
typed delegate returning the same string. That comparison measures only the
getter. The binding already resolves member metadata at setup and uses stored
descriptors for updates. Preserve manager ownership, change events,
conversion, validation and two-way event order in any future accessor seam.

The first Windows smoke run on .NET 10.0.15 passed all seven intervals.
Managed allocation was 99,586,944 bytes during control and binding activation,
6,560,272 for source notifications, 8,964,280 for target edits and 2,961,608 for
rebindings. Both warmed accessor-only loops reported zero managed allocation
for this reference type. The machine was busy, so the timings are diagnostic.
A matched unbound control setup and several fresh-process trials are required
before attributing any activation cost to the binding engine.

## Fresh-process Windows measurements

Four fresh offscreen processes ran the exact Release fixture from
`bdb75f92388ce72b98517844c9092ca7218ae05e` on .NET 10.0.15. All seven workload
checks passed in each process. The highest accepted pretrial CPU reading was
27.08%. The planned fifth process did not start because its CPU samples were
64.26%, 53.55% and 59.95%. The earlier high-load smoke and refusal remain in
their original records.

| Workload | Median wall time (ms) | Wall-time range (ms) | Median managed allocation (bytes) |
| --- | ---: | ---: | ---: |
| First binding after fixture setup | 24.106 | 23.245–26.413 | 397,120 |
| Activate 10,000 controls and bindings | 4,026.811 | 3,703.845–4,917.343 | 98,816,064 |
| Deliver 10,000 source notifications | 79.766 | 77.004–82.470 | 6,560,272 |
| Submit 10,000 two-way target edits | 101.553 | 95.054–117.138 | 8,963,896 |
| Rebind one realized control 1,000 times | 22.116 | 16.091–41.135 | 2,961,996 |
| Read a cached property descriptor 10,000 times | 0.832 | 0.534–0.882 | 0 |
| Read a typed string getter 10,000 times | 0.692 | 0.455–0.705 | 0 |

First binding starts after panel and surface setup in a fresh process. The
activation, notification, edit and rebind intervals follow that first use.
The two getter intervals run after 1,000 paired warmup reads and isolate the
string accessor. Activation includes control and source model creation. Use a
matched unbound workload to attribute its time and memory to binding, and
measure application startup and release comparisons separately.

The owner archive `2.0.0/S03-binding-cost-baseline/bdb75f9-20261211-low-load`
retains all pretrial CPU samples, raw results, input assembly hashes and scripts.
The ten-file manifest SHA-256 is
`53e601f0679a94925f071cb47c981dec9a9d206fae660d01641c2c60b3c1d658`.
The follow-up attempt also stopped at the CPU gate, with readings of 44.51%,
52.42% and 60.09%. Its separate three-file archive
`2.0.0/S03-binding-cost-baseline/bdb75f9-20261211-followup-refusal` retains the
refusal under manifest SHA-256
`86504dcd5bd57f0642a8d4b99b5502a2bc0c6f18bb5a5b14a17272cd727290f2`.

## Matched activation comparison

Use a fresh Release process for each arm. Alternate the order across pairs and
retain the receipts with their pretrial load samples.

```powershell
dotnet run -c Release --no-build --project scripts/tests/fixtures/BindingBaseline -- artifacts/matched-bound-01.jsonl --matched-activation bound
dotnet run -c Release --no-build --project scripts/tests/fixtures/BindingBaseline -- artifacts/matched-unbound-01.jsonl --matched-activation unbound
```

Each arm runs the same first-binding interval before the matched activation
interval. It constructs and attaches 10,000 Labels, creates and retains the
same source model for each Label, suspends the same parent layout, and verifies
the same final text. The bound arm attaches the existing Binding. The unbound
arm reads the model and assigns the text directly. The paired difference
estimates the incremental cost of this Binding setup in this workload.
Notification, two-way update, rebind and getter results remain in the original
seven-workload mode.

Next compare targeted value-type, conversion and virtualized-template cases
through the same Binding path. Evaluate trimming and Designer constraints
before recommending a public typed-accessor API. [#335](https://github.com/ProGraMajster/ModernFormsNext/issues/335).
