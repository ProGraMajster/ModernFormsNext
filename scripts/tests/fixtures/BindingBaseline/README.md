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

Next compare targeted value-type, conversion and virtualized-template cases
through the same Binding path. Evaluate trimming and Designer constraints
before recommending a public typed-accessor API. [#335](https://github.com/ProGraMajster/ModernFormsNext/issues/335).
