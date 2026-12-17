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

Next compare targeted value-type, conversion and virtualized-template cases
through the same Binding path. Evaluate trimming and Designer constraints
before recommending a public typed-accessor API. [#335](https://github.com/ProGraMajster/ModernFormsNext/issues/335).

## Compiled source getter comparison

Run a fresh Release process with a new receipt path for each arm.

```powershell
dotnet run -c Release --no-build --project scripts/tests/fixtures/BindingBaseline -- artifacts/compiled-direct.jsonl --compiled-comparison direct
dotnet run -c Release --no-build --project scripts/tests/fixtures/BindingBaseline -- artifacts/compiled-classic.jsonl --compiled-comparison classic
dotnet run -c Release --no-build --project scripts/tests/fixtures/BindingBaseline -- artifacts/classic-context.jsonl --compiled-comparison classic-context
dotnet run -c Release --no-build --project scripts/tests/fixtures/BindingBaseline -- artifacts/compiled-typed.jsonl --compiled-comparison compiled
dotnet run -c Release --no-build --project scripts/tests/fixtures/BindingBaseline -- artifacts/compiled-context.jsonl --compiled-comparison compiled-context
```

The internal candidate replaces the direct source getter with a shared typed delegate. It uses
the existing binding manager, descriptors for metadata and event subscriptions, conversion and
target setters. It continues to use the descriptor for an incompatible or custom descriptor
source. Source replacement clears the old binding and checks that old notifications cannot
change the target. Recycling repeatedly reuses 128 realized controls for eight rounds.

The match uses the same controls, source objects, values, and panel layout as the established
[#668 comparison](https://github.com/ProGraMajster/ModernFormsNext/pull/668#issuecomment-7745458422).
This fixture adds notifications, replacement and recycling and has its own receipts. Three fresh
processes per arm ran in rotating order. All value and stale-source checks passed. The largest
accepted pretrial CPU sample was 15.0%. The table reports median wall time in ms and UI-thread managed allocation
in bytes per workload.

| Workload | Direct ms / B | Classic ms / B | Compiled source read ms / B |
| --- | ---: | ---: | ---: |
| Activation (10,000) | 1,799.31 / 67,645,656 | 2,338.50 / 101,944,672 | 2,344.62 / 102,072,680 |
| Notifications (10,000) | 19.47 / 1,760,000 | 36.23 / 6,560,272 | 36.78 / 6,560,272 |
| Source replacement (10,000) | 19.57 / 2,080,000 | 650.23 / 32,900,232 | 645.58 / 32,897,008 |
| Recycling (1,024) | 3.30 / 393,216 | 88.42 / 3,932,160 | 81.24 / 3,932,160 |


The timings overlap for the two Binding arms, and the source getter alone did not reduce
notification or recycling allocations. The next experiment should measure manager/metadata
setup and target, event subscription and allocation costs before selecting a public compiled
binding API. Runtime trimming and NativeAOT require separate coverage of the remaining
descriptor path. Owner archive `S03-compiled-binding/20261215-first-comparison`, manifest SHA-256
`73baba7ecfb8f764f83e2663ef0199333a6d17c6140037f468df715b405d69d2`.

### Lifecycle attribution

Set `MFN_LAB_BINDING_DETAIL=1` for lifecycle attribution. The receipt measures
inclusive phase time and current-thread allocation for source and target
descriptor discovery, context lookup, weak manager sweeps, manager
registration and removal, subscriptions, conversion and setter work. These
phases nest. Compare an instrumented series to the same instrumented series.

The typed context arm retains the shared BindingContext and coalesces its weak
manager sweep between observed GC collections. It uses the normal sweep when
weak references have been exposed through collection APIs. Source replacement
and recycling use the existing binding collection and notification lifecycle.

The classic-context arm uses the original descriptor-based binding and only opts the
shared context into coalescing. Custom type descriptors and exposed weak handles keep
eager sweeping. Weak-entry cleanup uses in-place removal on .NET's dictionary
enumerator and allocates no scratch list for expired keys.

The December 16 classic-context comparison used three fresh Release processes per arm on
`ab9341916ccbf87d70ff8ae6d9f9825ed9a5fd49`. Replacement medians were 1394.15 ms for classic
and 244.31 ms for classic-context. Recycling medians were 165.29 ms and 18.76 ms,
with 3,932,160 B in both arms. Activation medians were 3110.52 ms and 3448.77 ms.
Host CPU samples before runs ranged from 0% to 16%. Keep these results scoped to
the matched case. Owner archive `S03-compiled-binding/20261216-classic-context`,
manifest SHA-256 `d9c82c0392cfb0cc4468d8627dc740fe80827872a79ec390d1e6d761944c8608`.

### December 17 classic binding attribution

The same comparison binary ran two fresh processes per arm with the lifecycle
probe enabled. The classic activation intervals were 4191 and 2213 ms.
The classic-context intervals were 2334 and 2111 ms. The two samples per arm and
their spread do not establish an activation regression. Keep the prior
uninstrumented activation observation and use a longer balanced repeat for
the decision.

Both arms again allocated exactly 3,932,160 B during 1,024 recycling operations.
Classic recycling spent 76–230 ms in weak-manager sweeps. The optimized
runs scheduled zero sweeps in the measured window. The optimized arm measured a
2,105,344 B inclusive manager-registration scope, 622,592 B inclusive target
writes, 475,136 B source subscriptions and 327,680 B source unsubscriptions.
The source read recorded 0 B. Descriptor discovery recorded 147,456 B at
the source and 409,600 B at the target. These scopes can nest and must be
compared independently. This identifies manager registration, notifications
and target writes as priorities for allocation attribution within the existing
lifecycle. The fixture still checks retired-source detachment and current value
propagation.

Source `ab9341916ccbf87d70ff8ae6d9f9825ed9a5fd49`.
Owner receipt `S03-compiled-binding/20261217-classic-attribution`.
Manifest SHA-256 `8bbfc0282282a74cadb31510a3a02a7a4e35698e2bb5af1d6293c69f7dab39fd`.

### Notification delegate attribution

Four fresh `classic-context` Release processes per arm used the same reversal-balanced comparison on .NET 10.0.16. Control `c6ad405658ca920884182521e8d7734199029a9f` records exclusive and nested descriptor, manager and subscription phases. Candidate `f4c07cfb36a3c2828349e52d28e6eec1768be3e1` reuses source and target notification delegates across descriptor registration and unregistration.

| Workload | Control B/operation | Candidate B/operation |
| --- | ---: | ---: |
| Recycling | 3,840 | 3,608 |
| Source replacement | 3,286.119–3,286.127 | 3,054.118–3,054.131 |
| Notifications | 656.027 | 656.027 |

Source subscription allocated 475,136 B in the 1,024 recycling operations on the control and 409,600 B in the candidate. Source subscription, unsubscription and total recycling are different scopes. Use own-phase charges when attributing a total. Source and target notification handlers reference the binding, and each attach or detach still uses the active descriptor and component. The fixture checks current-value propagation and retired-source notifications. These trials characterize allocations. They do not establish a timing gain or NativeAOT support.

Owner receipt `S02-frame-pacing/20261217-follow-up/binding-delegates`, manifest SHA-256 `e943934d9c4938f4438d2c068915248d020e505c13a0bd72b1a903b65c6f7bf4`.

### Source generation qualification

The current getter and context probes still use descriptor discovery for notification, conversion and destination writes. A Roslyn incremental generator could emit typed endpoints for explicit code-first declarations. Require compile-time symbols for both direct members, accessible accessors and a supported notification contract. Diagnose unsupported, ambiguous and incompatible declarations at the declaration site. Leave the existing string-path API available for runtime-defined bindings.

1. Emit stateless source and destination delegates cached per member pair. Start with a direct source read, a typed destination assignment, and an `INotifyPropertyChanged` subscription for a supported source. Prefer generated direct member access over reflective discovery of the same accessors so the compiler and linker can see the dependencies. Static delegates must never capture a source instance, control or binding manager.
2. Apply the delegates inside the existing `Binding` and manager lifecycle. `PushData` retains update order, conversion, formatting and BindingComplete behavior. Any future reverse path uses `PullData` and the existing validation flow. Each activation owns its exact notification attachment. Source replacement and recycling remove that attachment before accepting the next source. The generated path uses the existing BindingContext and weak-manager rules.
3. Select the fast path only for the endpoint and runtime types it was generated for. Fall back through the ordinary descriptor path for custom descriptors, unsupported paths or notification contracts, and ambiguous runtime substitutions. Preserve the existing conversion and validation hooks. Qualify runtime-supplied converters and reverse writes separately before expanding the fast path.
4. Qualify the same consumer source under JIT, `PublishTrimmed` and `PublishAot`. Each execution must activate the published app, change the live source, replace it, reject retired-source notifications and complete recycling and validation with the same results. Track linker and AOT warnings attributable to the typed path and its compatibility fallback. Compare direct assignment, classic binding and generated binding on the existing activation, notification, replacement and recycling workloads.

This proposal leaves declaration syntax and public API for a separate design review.

The Windows follow-up again built the trimmed binding consumer, whose target
`Text` descriptor appeared read-only at runtime. The statically referenced
endpoint control passed. NativeAOT stopped before linking. The installed MSVC
tool binaries lacked the standard Desktop C++ x64 libraries and Windows SDK
libraries. The owner receipt is `S03-compiled-binding/20261216-trim-aot-followup`.

[TypeDescriptor trimming annotations](https://learn.microsoft.com/en-us/dotnet/api/system.componentmodel.typedescriptor.getproperties)
