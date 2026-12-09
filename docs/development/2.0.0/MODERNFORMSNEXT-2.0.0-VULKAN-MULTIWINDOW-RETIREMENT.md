# ModernFormsNext 2.0.0 — Windows Vulkan multiwindow retirement

Audit of the experimental Windows retirement fixture from #586 found a single process-wide quarantine reference. A second unresolved target could replace the first reference, and the next paint checked that reference even for Vulkan sessions already admitted. The candidate reserves capacity before allocation and retains each unresolved owner independently. When the three-session fixture budget is exhausted, a new target follows the existing fallback policy. Already admitted sessions continue. Proven teardown releases its reservation. An unresolved queue retains its pinned native resources, with no age-based destruction. [Shared lifecycle](MODERNFORMSNEXT-2.0.0-VULKAN-SHARED-LIFECYCLE.md)

## Targeted evidence

The fake-clock policy ran five checks, including independent timeouts, an independently progressing peer, denial before over-allocation and capacity return after a proven close. The Release x64 fixture built with zero warnings and zero errors.

Both physical cases used an RTX 5090 with driver 621.47 and Vulkan synchronization validation. The fixture opened three windows on one dispatcher and withheld retirement observation in two of them after live presents. Both affected windows switched to Software under the explicitly configured fallback policy. A fourth window exceeded the queued Vulkan admission budget and rendered through Software. The unaffected window kept presenting with the original engine, then closed and retired its swapchain. Neither held queue released its unproven frame. Sampled Vulkan validation error counters were zero.

| Engine | Healthy presents when both faults were detected and at close | Dispatcher ticks | Reserved owners at peak and after healthy close | Sampled private process memory (MiB) |
| --- | ---: | ---: | ---: | ---: |
| Ganesh | 59 → 67 | 67 | 3 → 2 | 489.0–493.4 |
| Graphite | 59 → 67 | 67 | 3 → 2 | 492.9–534.8 |

The control with omitted Software fallback retained both quarantines and showed that the healthy peer kept rendering, but correctly failed the scenario's requirement that the affected forms switch to Software. The final explicit Software policy exercised that required branch. Earlier warm-up failures and that diagnostic control are preserved with the final runs.

These runs cover bounded owner counts, independent window progress, and preservation of submitted ownership. Each ran about 3.5 seconds and observed at most one pending frame per affected window within a two-slot configuration. Process samples are diagnostic, and a long soak, attributable GPU residency, larger surfaces, real device loss and late reclaim of quarantined native work remain open. The fixture cap is a count of retained owners, with no claim about a fixed byte budget or production-ready multiwindow Vulkan.

## Reproduction and receipt

Build `GaneshVulkanFrameworkQualification.csproj` against the verified Windows framework output and the unified Skia pair. Enable the reviewed Vulkan validation layer. Run `--retirement-policy <fresh.json>` with no window, then `--retirement-multiwindow <fresh.json> ganesh` and `--retirement-multiwindow <fresh.json> graphite` in separate processes with a 23-second external watchdog. The windows are visible and close after the test. The validation layer and exact artifact checks use the same local setup as the S02-f10 qualification.

The tested fixture source is `b520caedcf17ca1e52b03297aea462ff043ec5eb` and binary SHA-256 is `292003e7589081736a50a69951769db8fc24acc5af68cb1d474a2ddeae1021a2`. The physical owner store contains 20 verified files in `2.0.0/S02-f10-vulkan-multiwindow/b520caedcf17ca1e52b03297aea462ff043ec5eb/physical-20261208`. The `SHA256SUMS` digest is `89cbe64c7678342e2865e559ddec232dae4489116cccdfd5bae03ee50ddbddce`.
