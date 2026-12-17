# Compiled Binding endpoints

The Source Generator candidate targets statically known source and target endpoints. It supplies generated accessors to the same Binding lifecycle that registers with BindingContext, reacts to property notifications, validates updates, performs conversion, and detaches recycled rows. The generator should emit immutable metadata and static delegates. It should leave per-source subscriptions and lifecycle state with the Binding instance.

## Generated contract

- A source endpoint identifies its declaring type, value type, property name and generated getter. Two-way bindings also require an accessible generated setter. An unsupported or unbound member retains the existing fallback.
- A target endpoint identifies a verified control property and generates accessors and a change-event bridge where the binding mode needs one. Target updates preserve the public property setter and its invalidation behavior.
- Keep conversion, validation, formatting, null handling, error notifications and update policy in Binding. The generated plan advertises its capabilities so Binding can decide whether to reuse the generated endpoint or use the existing descriptor path.
- Recheck source identity and endpoint validity during replacement, template recycling, and manager changes. Release event handlers in the current detach paths. A reusable plan may retain types and static delegates. It must release individual source, target and manager objects after detach.
- Preserve custom descriptors and other runtime substitutions through the descriptor fallback. For trimming and NativeAOT, emit diagnostics for bindings that reach an unsupported dynamic endpoint unless the application explicitly preserves its metadata. Static generated plans should compile without introducing runtime code generation.

## Qualification

Compare direct assignment, classic Binding, classic Binding with coalesced cleanup, compiled getter-only, and generated endpoints under the same activation, update, conversion, source-replacement and recycling workloads. Include path changes, inherited targets, custom descriptors and slow validation. Verify fallback using the same public binding behavior.

Each retained-memory run should force collections at several generations and verify retired sources and managers become collectible while live sources continue to notify. Enumeration and CopyTo expose weak handles, so the existing eager cleanup contract remains relevant after either operation. The trimming and NativeAOT consumers must execute the same binding expectations. A hand-written static endpoint fixture qualifies the contract shape ahead of generator implementation.
