# ModernFormsNext 2.0.0 — S02-c report

## Status and scope

S02-b was integrated via PR #558 as `ad10f5ae155b299ff0ed2f9047586a5b519d1846` after required `build` for `d43abbad7074f803969bdc5c777c0a58b6f5cd06`. The corpus and evidence 3.x constitute S02-c1. PR #559 was integrated as b9026d6bf699c447bfd23d18c54169282ea0e90c after a green build for 34d7030b7f08d557266ad91867ff24845965ede8. A separate PR #560 presents the software migration and its qualification. #64, #58, #114, #337, and #419 remain open. [PR #558](https://github.com/ProGraMajster/ModernFormsNext/pull/558) · [Build S02-b](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46149867583/job/140993991750) · [PR #559](https://github.com/ProGraMajster/ModernFormsNext/pull/559) · [Build S02-c1](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46155194152/job/141010196945) · [PR #560](https://github.com/ProGraMajster/ModernFormsNext/pull/560) · [S02-c2/c3 controls](https://github.com/ProGraMajster/ModernFormsNext/pull/560/checks)

## Dependency recognition

The highest stable number visible 28 of November 2026 in indexes NuGet for SkiaSharp and required packages is **4.158.0**. GitHub has an official release v4.158.0 from 27 of November. Visible 4.159.0 has RC status. Candidate verification includes its actual graph, native libraries, and SDK. `SkiaSharp.Views.Android.dll` comes from package `SkiaSharp.Views`; a separate identifier `SkiaSharp.Views.Android` returned 404 in the index. [NuGet SkiaSharp](https://www.nuget.org/packages/SkiaSharp) · [Opublikowane wydanie 4.158.0](https://github.com/mono/SkiaSharp/releases/tag/v4.158.0) · [API changes from v4.148](https://github.com/mono/SkiaSharp/blob/main/documentation/docfx/releases/4.148.0.md) · [SkiaSharp.Views 4.158.0](https://www.nuget.org/packages/SkiaSharp.Views/4.158.0)

| Layer | Base 3.x | Kandydat 4.x |
| --- | --- | --- |
| SkiaSharp in WindowKit and Windows, Core indirectly | 3.119.2 | 4.158.0, `net10.0`, and proper Windows assets |
| NativeAssets Win32, Linux, macOS i Android | 3.119.2 | 4.158.0. Win32 x86/x64/ARM64 packages, Linux including x64/ARM64/musl, Android ARM/ARM64/x86/x64. Linux and macOS were evaluated at the graph, RID, and packaging level. |
| Android `SkiaSharp.Views` | 3.119.2 | 4.158.0, library for Android with groups `net10.0-android36.0` and `net9.0-android35.0` |
| RichTextKit | 0.4.167, pakiet deklaruje starszy Skia/HarfBuzz | 0.6.175 deklaruje SkiaSharp i SkiaSharp.HarfBuzz od 4.153.1 |
| SkiaSharp.HarfBuzz, HarfBuzzSharp | SkiaSharp.HarfBuzz 2.88.7, Windows HarfBuzz 7.3.0.1, przechodni native Linux 2.8.2.3, Android sample HarfBuzz 14.2.1.1 | SkiaSharp.HarfBuzz 4.158.0, HarfBuzzSharp 15.0.0 as well as native Windows, Linux, macOS, and Android 15.0.0 according to the graphs of respective hosts. |

Skia 158.0 was indeed loaded on Windows. On Android, the Views library and native resources result from the platform graph, not from a neutral TFM declaration. Base packages still deliver .NET 10 compilation. A fresh Windows consumer uses the same packages on CLR 10 or 11. Android attempts use .NET for Android 36.1.118 or 37.2.29 depending on the consumer's SDK.

## Text audit and corpus

`Font` converts family, weight, and slope to a shared typeface from the existing cache. When the family is unavailable, it selects the default family style. `FontResolutionDiagnostics` observes this level. The font order for glyphs comes from breaking into runs and falling back to RichTextKit. `TextMeasurer` and shared `DrawText` build `TextBlock` from the same parameters, and rendering clips it. `RichTextBox` and `TextBoxDocument` map RichTextKit indices to UTF-16. MarkdownEditor uses an existing source editor and MarkdownViewer, and document preview uses the same shaping. IME works through focus and text session, not font selection.

`multilingual-text-v1` has 15 cases covering Polish, Latin, Cyrillic, Greek, CJK, Arabic, Hebrew, Devanagari, Bengali, bidi, emoji, ZWJ, variant selectors, combining characters, BMP-outside characters, and multi-line. TestHost checks rendering, clipping, metrics, hit testing, selection, and text restoration after cancelled composition. It records actual run fonts, directions, glyphs, and cursor positions. The image scenario checks PNG, pixel values, 24 new renders, and borrowed image behavior after host closure.

Windows measurements use system fonts. Baseline has Arial 7.07, Segoe UI Emoji 1.70, Segoe UI Symbol 6.24, Yu Gothic UI 1.95, Malgun Gothic 6.69, Nirmala UI 1.46, Sans Serif Collection 1.02. The archive contains versions and hashes, without font distribution. In the CJK fallback sample, it selects Yu Gothic UI and Malgun Gothic; for Indian scripts, Nirmala UI. U+FE0E and U+FE0F can look identical and colored already in 3.x in this environment. In raw results, a multi-line run separator may have glyph ID 0. Separators do not constitute a visible missing glyph. The result does not indicate full qualification of all installations and IME overlays.

## Pre-change baseline

| Seria | Result |
| --- | --- |
| Accurate `v1.12.1`, fresh package consumer NuGet | Five starts and three scrolls, median Main → full paint 333,039 ms, p95 paint during scrolling 6,520–6,801 ms. |
| `ad10f5a`, software 3.119.2 | Five starts and three scrolls, median 332,292 ms, p95 paint 5,531–5,735 ms. |
| Android emulator API 34 x64, software 3.119.2 | Three fresh processes in a separate fixture. 120 steps and 122 callbacks per trial. p95 callback 64,812–66,922 ms. |
| High DPI 3.x | TestHost and actual HWND with injected DPI 100/125/150/200/225%, partial paint and buffer 5K/225%. The existing display transition trial achieved PASS with real OS mode and secondary virtual monitor 5K. |

Windows reports RTX 5090 with version 32.0.16.2140, 1920×1080 and 144 Hz, 96 DPI, and balanced plan. VDD 5K was a separate output. Android emulator reports 1080×2400 and 60 Hz. Callback samples do not measure actual presentation. Previous approximately 238 968 B/frame and 26–31 ms interval at request 16 ms are retained as context. Reading the first process does not mean measuring after OS cache clearance. [Benchmark registry](performance-benchmarks.json) · [Surowy pakiet 3.x](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c1-3x.zip) · [Measurement rules](PERFORMANCE-BENCHMARKS.md)

Selective tests before migration. Corpus and image **7/7**. TestHost and related DPI, snapshot, rendering, and IME tests **127/127** before adding the image trial. Core **81/81**. Fit geometry, clipping, and positions are a representative cross-section that can be repeated after dependency changes. ARM64 device requires a separate trial. Android remains Experimental.

<a name="port-renderera-software"></a>

## Software renderer port

Sampling was specified in drawing calls. Standard buffer copies use nearest pixel. Paths previously using high quality apply Mitchell filter, preserving color or alpha filter in SKPaint. Geometry paths are built by SKPathBuilder. Detach passes path ownership, and Dispose releases the builder, temporary path, and replaced cache entries. Rendering classes retain existing bitmap and handle ownership rules.

The first run detected a regression in geometry transformation. Skia 4 could convert an overflowed path to empty and skip the finiteness check. The candidate detects point loss during affine transformation and restores ArgumentException. The original test passes in Debug and Release. A separate profiler contract test preserved result 0 B. The first extended run recorded 8088 B, so we preserve both results.

DrawBitmap in 4.158.0 still converts a mutable bitmap to an image before clipping. We preserved ExtractSubset and a limited, safe copy on the software path. Partial and full render pixel comparison and actual HWND passed tests. Range attempts for 100/125/150/200/225% include buffer 5K/225% and maximization. Actual OS transition from 96 to 216 DPI and back uses an FHD monitor and virtual output 5K. A separate physical panel 5K remains outside the collected material. [Source of the internal copy in SkiaSharp 4.158.0](https://github.com/mono/SkiaSharp/blob/v4.158.0/binding/SkiaSharp/SKCanvas.cs)

<a name="zmiana-publicznego-api"></a>

## Public API changes

SkiaSharp 4.x removed the SKFilterQuality type from the build contract. WindowKit exposes ToSKSamplingOptions instead of the former ToSKFilterQuality. ApiCompat reports CP0002 against public WindowKit v1.12.1. The old source reports CS0117, and an unchanged compiled application calling the former method reports MissingMethodException. The new call passes and loads Skia 158.0. A separate, binary-unmodified consumer of standard APIs ran on the same candidate libraries.

~~~csharp
using ModernFormsNext.WindowKit.Media.Imaging;
using ModernFormsNext.WindowKit.Skia;

var sampling = BitmapInterpolationMode.HighQuality.ToSKSamplingOptions();
canvas.DrawImage(image, destination, sampling);
~~~

## Typography result

Across five scales and in the editor path, measured metrics, run directions, font selections, glyphs, and cursor locations were preserved. Pixel differences in the corpus are concentrated mainly in emoji areas. In the 100% sample, 2229 differs from 441600 pixels. Both selector variants can still appear colorful. The control image with scale 150% preserved SHA-256 PNG in 24 refreshes. A representative corpus of 3.x and 4.x was visually verified. IME testing includes composition model and cancellation. Various physical keyboards and system overlays require further qualification within #337.

## Windows. Earlier diagnostic comparisons

Repeated measurements include the same five fresh processes for startup and three independent processes for scrolling. Both versions ran on .NET 10.0.15 with the same workload, adapter, driver, DPI, 144 Hz, and power plan. The repeat measures 4.x (9beaa38) and 3.x (34d7030) in order 4.x → 3.x. The base 3.x has the same framework sources and PerformanceLab as ad10f5a, on which the first series was built. The following scrolling percentiles are medians from three trials after 120 measured callbacks. The owner confirmed game operation during repeat 16:08:15–16:08:48. Game mode is Borderless Fullscreen. Therefore, this pair documents operation under competing host load and does not qualify the migration performance result.

| Metric | 3.119.2 | 4.158.0 |
| --- | ---: | ---: |
| Main → first full paint, median [ms] | 372,07 | 389,09 |
| Median from four startups after the first [ms] | 370,64 | 386,45 |
| Native paint p50 / p95 / p99 [ms] | 4,81 / 6,73 / 7,98 | 4,69 / 6,49 / 17,28 |
| Framework render p50 / p95 / p99 [ms] | 4,38 / 6,30 / 7,53 | 4,35 / 6,10 / 16,66 |
| Layout p50 / p95 / p99 [ms] | 0,189 / 0,423 / 0,689 | 0,196 / 0,432 / 0,630 |
| Buffer submission p50 / p95 / p99 [ms] | 0,270 / 0,513 / 0,778 | 0,274 / 0,480 / 0,594 |
| Callback interval p50 / p95 / p99 [ms] | 28,37 / 32,33 / 32,94 | 30,06 / 32,24 / 34,91 |
| UI thread managed allocations p50 / p95 / p99 [B] | 238 968 / 249 432 / 362 856 | 191 744 / 202 208 / 256 328 |
| Process CPU in scroll trial, median [ms] | 1640,63 | 2000,00 |
| Final Working Set / Private Bytes, median [MiB] | 105,76 / 64,48 | 104,60 / 63,27 |
| Containers realized / reused | 27 / 284 | 27 / 284 |

The first wave showed a change in startup median from 332,29 to 380,88 ms and an increase in the p99 native paint median from 7,18 to 15,40 ms. The waves came from separate measurement windows without documented background activity measurement. In the repeat with the game, the p99 median exceeded 2 times the result of 3.x. In 4.x, in each trial, both slowest measured frames coincided with a Gen0 collection. In 3.x, only the slowest of them had such a record. The temporal dependency allows explaining which samples shift p99. The profile itself does not resolve the cause of the additional collection or its duration. The magnitude of the startup change depends on the wave. Assigning startup and tail distribution changes to migration requires another pair without active load. Two collected waves 4.x show the same UI allocation median, 19,8% lower than the observation 3.x for this workload.

None of these times is a measurement of actual presentation. Fresh processes and potentially warmed cache are kept separate. Lack of OS cold cache qualification and long soak. Short image test and scrolling sessions confirm resource ownership and continuity of trials within recorded bounds.

[Measurement program](PERFORMANCE-BENCHMARKS.md) · [Register](performance-benchmarks.json)

## Android. Packaging and launch

| Trial | Evidence |
| --- | --- |
| Consumer on .NET 10 | Neutral TFM and Android, Debug APK, Release APK/AAB ARM64, Mono AOT, trimming, min API 23, expected manifest and native Skia and HarfBuzz. |
| Consumer on .NET 11 | Debug ARM64 and x64, Release ARM64 APK/AAB, CoreCLR with ReadyToRun and trimming, minimum API 24, and target API from workload 37.2.29. |
| ABI / 16 KB pages | Analysis of ELF files for four ABI packages of Skia and HarfBuzz showed alignment of 16 KB. Release APK ARM64 .NET 10 and .NET 11 as well as tested Debug APK .NET 11 passed zipalign. Package verification and system trial with pages 16 KB are separate evidence. |
| Emulator API 34 x64, 4 KB | Base and candidate completed after three processes, 120 viewport updates and 122 callbacks. Candidate 9beaa38 loaded Skia 158.0 and rendered the body. |
| Emulator Android 16 API 36 x64, 16 KB | Read PAGE_SIZE 16384. .NET 10.0.15 and .NET 11.0.0 loaded Skia 158.0 and completed after 120 updates. APK .NET 10 comes from 9beaa38. Consumer APK .NET 11 uses local packages 00ef1bc. Both trials are launch qualification. |
| Android device 16 ARM64, 4 KB | ADB confirmed model, API, architecture and SHA-256 of installed fixture 3.x. The trial did not return results with locked screen, and the next installation required confirmation. Lack of device wave and runtime ARM64 candidate. |

On the emulator, p95 callback in 3.x was 64,81–66,92 ms. In 4.x it was 58,26–88,82 ms, while the host worked in a window with background load. Trials confirm operation of both versions. Emulator time comparison has diagnostic status. Source data contains CPU, PSS, allocations and GC markers separately. Actual presentation and power draw remain for separate sessions. In both API images 34 the flag sequence from ZWJ shows a separate flag symbol and missing glyph. On the same API image 36/16 KB both versions show partially obscured body start under the window bar. The phenomenon already occurs in base 3.x.

Preparation of consumer .NET 11 showed that cache placed in the project directory ended up in resource globs. Moving cache next to the project eliminated AAR duplication. Restore Release with configuration ReadyToRun fetched correct dependencies. Both issues concerned isolated trial preparation.

Managed Android tests include lifecycle reducer, input sessions, motion events, and surface lifecycle. The existing attempt NativeView on Release APK with Mono AOT (9beaa38) achieved 47/47 on the Android emulator 16/16 KB. It verified actual views, clipping, focus, synthetic input, keyboard, configuration change, Activity recreation, view resume, and view release. Physical ARM64 tests remain open. The backend status is Experimental. [Methodology for checking pages 16 KB](https://developer.android.com/guide/practices/page-sizes)

## Windows, packages, and Designer

Debug and Release were built sequentially using SDK 10.0.404 and the dotnet build command ModernFormsNext.slnx with -m:1, UseSharedCompilation=false, and WindowsTargeting. Existing VSTHRD010 warnings are visible in the VSIX build. Verified 14 files of NuGet and 13 symbol packages from the local feed. Fresh templates launched CLR 10 and 11 and loaded the same candidate native library. ApiCompat passed Core, common backend, and Windows. Designer assembly comparison passed. Android assembly comparison ended without detected API changes, with warnings regarding generated resource references.

Standard VSIX 1.12.1 build 9beaa38 launched a private Visual Studio profile 18.12.12405.243. Package byte compatibility and installed host were confirmed via SHA-256. The editor responded via IPC and exited normally after closing the document. The run did not use an executable project preview. Designer tests include rendering, layout, save, and state playback. Additional editing in a real project in both modes requires an available desktop.

## Controls and decision

The first required PR build #560 showed two discrepancies. Ripple with a transparent background returned 41 for the green channel, while the existing test assumed a maximum of 40. Isolated measurement of raw pixels showed a Skia quantization change with unchanged alpha. The assertion now checks the exact color after premultiplication and reversing that operation. Geometry, position, clipping, and alpha maintain assertions. The threshold for the second test, virtualization allocations, remains 0 B. Its first failure with 6872 B was kept in the CI log. After changing the ripple test, the selective Release run ended with result 43/43, including for virtualization allocations and profiler. TestHost 137/137, Windows 170/170, Android 52/52, and Designer 372/372. Additional build and the same selective Core filter on 3.x and 4.x yielded 229/229 each, including 0 B in both tests. Failures from the full run were not reproduced in this comparison.

**Assessment after previous round: NO-GO for software-4x.** Missing clean Windows pair, evidence from physical Android, and full cycle in Designer, plus owner decision to change public API. Android launch 16 on pages 16 KB was confirmed on x64 emulator. Measurements during gameplay and unstable emulator times do not provide a basis for attributing improvement or regression solely to SkiaSharp. The status of the required check for the current commit is published by the PR Checks card #560.

[First CI result](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46156968162/job/141015645941) · [Current PR checks](https://github.com/ProGraMajster/ModernFormsNext/pull/560/checks) · [Log and evidence sums](performance-benchmarks.json) · [Qualification archive](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-4x.zip)

## Final Windows session without gameplay

After owner confirmation, an interleaved series of 3.x/4.x and 4.x/3.x was launched. Each variant used the same source version PerformanceLab, five startup processes (`flow-96-controls-v1`), and three virtualized-scroll processes (`collection-100k-fixed-56px-v1`). The comparison includes Skia 3.119.2, RichTextKit, and HarfBuzz in revision configuration 34d7030, as well as the Skia stack 4.158.0 from revision 9beaa38. The difference in production sources between 9beaa38 and c6dfe0d is empty. Each scrolling attempt includes 120 measured frames. The provided p50/p95/p99 are percentile medians from three attempts, with distributions saved in the archive. A positive change indicates a higher value after migration.

Hardware: i9-14900K, RTX 5090, driver 32.0.16.2140. Common environment: .NET 10.0.15 x64, SDK 10.0.404, software raster, Acer VG271 P, 1920×1080, 144 Hz, 96 DPI, and Balanced power plan. Display mode and power profile match before and after the session. Sampled CPU load 3,9–9,2% with median 5,95%, GPU 0–32% with median 2%. GPU temperature 46,08–49,58°C. No direct package CPU temperature reading available. Background registered normal DWM work, system services, and monitoring software. The owner confirmed no gaming in this session and Borderless Fullscreen gaming in the previous round. Previous series are retained as diagnostic. Official release series v1.12.1 and S02 archive have separate provenance.

| Windows metric | 3.x | 4.x | Change |
| --- | ---: | ---: | ---: |
| Main → first full paint [ms] | 229,74 | 259,40 | +12,91% |
| Process CPU during scroll attempt [ms] | 968,75 | 1 250,00 | +29,03% |
| Native paint p50 [ms] | 3,50 | 3,41 | −2,47% |
| Native paint p95 [ms] | 5,89 | 5,60 | −4,92% |
| Native paint p99 [ms] | 9,42 | 9,24 | −1,88% |
| Framework render p99 [ms] | 9,15 | 8,99 | −1,75% |
| Layout p95 [ms] | 0,446 | 0,448 | +0,47% |
| Buffer submission p95 [ms] | 0,287 | 0,269 | −6,25% |
| Callback interval p50 [ms] | 29,27 | 29,61 | +1,16% |
| UI managed allocations p50 [B] | 238 968 | 191 744 | −19,76% |
| UI managed allocations p99 [B] | 362 856 | 256 328 | −29,36% |

Allocation drop occurred in all pairs. Higher CPU cost and longer time to first paint are repeatable regressions of the entire stack in this session. CPU range 891–1125 ms for 3.x does not overlap with 1203–1422 ms for 4.x. Time to first paint range 228–235 ms does not overlap with 255–266 ms. Startup results include application and library initialization and JIT in a fresh process. No system cache reset. CPU measurement is the time of the entire process.

Native paint p99 range was 7,47–10,54 ms on 3.x and 5,61–10,40 ms on 4.x. The median difference falls within the spread. Diagnostic increases in native paint p99 from 7,98 to 17,28 ms and framework render p99 from 7,53 to 16,66 ms were not confirmed. Counters in measured frames yielded 2/2/0 and 4/1/0 for Gen0/1/2 collections in three attempts. Gen0 overlapped with 1/6 of the slowest frames in 3.x and 3/6 in 4.x. These counters establish co-occurrence. Establishing cause would require measuring pauses on the same timeline. Two separate samples of EventPipe were collected before refining the range. They are recorded outside the qualification series. Comparable pause time attributions, native allocations, or costs of individual SKPathBuilder, SKPath, bitmap, shaping, and cache operations were not derived from these attempts. Costs of SkiaSharp, RichTextKit, and HarfBuzz were not separated in the workload. Further p99 diagnostics and renderer fixes were not justified.

<a name="fizyczny-android-16-arm64"></a>

## Physical ARM64 device running Android 16

NX769J, API 36, arm64-v8a, actual pages 4096 B, screen 1116×2480 at 60 Hz and 480 dpi. ADB was authorized, and the screen unlocked. Hash of installed APK matched before attempts of each version. Three fresh processes 3.x (ad10f5a) and three 4.x (9beaa38) executed after 120 update and after 122 callbacks in software on .NET 10.0.15. Loaded native versions are respectively 119.0 and 158.0. Gen0 counters per process are 13 and 9 without Gen1/Gen2. Device result has a separate range from emulator x64/16 KB.

| Android metric, median from three attempts | 3.x | 4.x | Change |
| --- | ---: | ---: | ---: |
| First observed paint [ms] | 643,45 | 639,86 | −0,56% |
| Android callback p95 [ms] | 28,63 | 24,52 | −14,36% |
| Process CPU [ms] | 6 210 | 6 061 | −2,40% |
| Total managed allocations [B] | 59 621 984 | 43 347 032 | −27,30% |
| PSS [KiB] | 279 327 | 287 968 | +3,09% |

Android confirms smaller allocations and larger PSS in all trials. p95 ranges overlap, so the median shift on one device does not establish a general time advantage. The callback does not measure presentation latency. Android remains Experimental.

Touch, on-screen keyboard, and NativeViewHost passed Android instrumentation on NX769J in an isolated APK Release ARM64 with Mono AOT. Passed 47 assertions included scrolling and native view clipping, rotation to landscape and back, Activity recreation, background transition, return, and view release. A separate Debug control application loaded Skia 158.0, verified both source colors after PNG write and decode, and a screenshot confirmed both colors in the PictureBox control. The harness screen on both stacks captures text including fallback within its scenario. Sum of installed APKs and device reports are in the archive.

## Targeted regression control

VSTest ran 3/3 tests without recompilation and without full local regression. Profiler and virtualization tests maintained contract 0 B. Previous readings 8088 B and 6872 B were retained. The ripple test independently sets the input RGBA color (20, 40, 60, 50) for half the animation. Full coverage on a transparent background yields premultiplied values approximately (4, 8, 12, 50). After channel quantization inversion, the G channel may have 41. The test compares the full color resulting from Skia-side premultiplication, separately controls alpha, clip, and coverage after resizing. Wait does not read the drawing result and does not use pixel tolerance.

Owner accepted the public contract change. Changelog 2.0.0 and instructions describe mapping all modes, source and binary effects, before-and-after example, and the need to rebuild. [Migration guide](../../migrations/1.12.1-to-2.0.0.md)

<a name="visual-studio-designer-i-projekt-net-11"></a>

## Visual Studio Designer and the .NET 11 project

Visual Studio 18.12.12405.243 launched with a private profile from the candidate VSIX with `9beaa38`. The test project targeting `net11.0-windows` used local packages of the same revision from `SkiaSharp 4.158.0`. Disabled preview executable for the project was left as is. Editor features worked with the correct Visual Studio host, and the application was verified as an independent process with loaded CLR 11 and native Skia.

| Control | Integrated | Separate |
| --- | --- | --- |
| Opening the project and `.mfdesign` | Host as IDE child window | Host as its own top-level window |
| Controls, multilingual text, emoji, image, gradient | Verified on the Designer surface | Verified on the Designer surface |
| Selection, Text editing, code, save and reopen | `Integrated` saved in model and C# | `Separate` saved in model and C# |
| Launched modified application and closed correctly | Confirmed | Confirmed |
| Closed host, reopened with new process | Confirmed | Confirmed |

Launched applications showed saved button variants, embedded PNG, gradient, and shadow. Shadow evidence concerns a running form. On editor screenshots, the gradient is visible, and the area outside the control rectangle does not confirm the shadow effect there. The first save attempt with an inconsistent model and control code rejected the source protection mechanism. Sample data was synchronized with a generator having the correct hash. In the same sample, the logical name of the embedded PNG was corrected to match path `Assets/Embedded/SkiaQualification.png`. Qualification did not require changes in production code or weakening validation.

## Issue and gate status

| Item | Status |
| --- | --- |
| [#337 — glyph fallback, emoji, and shaping](https://github.com/ProGraMajster/ModernFormsNext/issues/337) | Open. Examined text sets and platform documented by report. |
| [#419 — migration SkiaSharp 4.x](https://github.com/ProGraMajster/ModernFormsNext/issues/419) | Open. Software-4x gate halts integration. |
| [#114 — PerformanceLab](https://github.com/ProGraMajster/ModernFormsNext/issues/114) | Open. Trial pairs and metadata fed the measurement program. |
| [#58 — runtime diagnostics](https://github.com/ProGraMajster/ModernFormsNext/issues/58) | Open. Counters, test results, and separate diagnostic traces are available. |
| [PR #560](https://github.com/ProGraMajster/ModernFormsNext/pull/560) | Open Draft for `develop/2.0.0`. Required [build](https://github.com/ProGraMajster/ModernFormsNext/actions/runs/46160207009/job/141025648898) concluded SUCCESS for `c6dfe0d5a469500e6a3eaf58f331f38fbea18d8d`. |

The p99 increase from older trials did not repeat, and the UI allocation decrease is reproducible. All relevant Windows pairs showed longer time to first full paint and higher process CPU time during scrolling. A decision by the owner regarding these costs is required before integration. Available traces do not isolate the contribution of SkiaSharp, RichTextKit, and HarfBuzzSharp, so they do not justify changes in the renderer. A separate evidence gate remains the lack of physical Android device 16 KiB. An earlier series with a game is retained as diagnostic evidence.

[Raw final data, sums, and qualification](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-final.zip) · [Measurement program registry](performance-benchmarks.json)

**Result of previous S02-c qualification — NO-GO.**


<a name="ukierunkowana-diagnostyka-windows"></a>

## Targeted Windows diagnostics

First paint and scrolling CPU were investigated once. Pairs were executed in interleaved order in separate processes with .NET 10.0.15 x64, on the same Windows, screen 144 Hz/96 DPI, and software renderer. The median sampled host load in the first part was 5,55%. Versioned scenarios and earlier trials are retained. Additional scenarios compare pairs SkiaSharp 3.119.2/4.158.0, RichTextKit 0.4.167/0.6.175, and HarfBuzzSharp 7.3.0.1/15.0.0. Libraries maintain compatible dependency sets. Direct Skia drawing trials bypass RichTextKit and HarfBuzzSharp. ETW measurements come from separate processes.

### First full paint

Medians from three new processes per version and scenario.

| Scenario | First native paint 3.x [ms] | First native paint 4.x [ms] |
| --- | ---: | ---: |
| Form with empty content | 45,70 | 66,32 |
| 96 buttons and labels without text content | 49,08 | 70,52 |
| 24 labels with text | 49,47 | 81,19 |
| PNG and geometry | 47,98 | 69,11 |
| Versioned 96-control workload | 53,82 | 83,19 |

Workload 96 controls again extended first paint by approximately 29 ms. Main → Shown time was 167,38 → 164,95 ms, Main → first full native paint 229,86 → 256,27 ms, render framework 45,90 → 74,67 ms, and recorded layout 16,60 → 16,80 ms. Empty form, PNG scenario, and textless controls still had text on the managed title bar.

In a separate empty form control, self-clearing the title reduced the native paint difference from 44,42 → 64,13 ms with title to 20,43 → 20,27 ms without title. Form size, decorations, and bar controls were retained. Kernel CPU ETW samples indicated stack `FormTitleBarRenderer → Topten.RichTextKit.FontRun.Paint → SkiaSharp.SKCanvas.DrawText → DirectWrite`. Module `dwrite` was a leaf in 1 → 13 samples of the first paint of an empty form and in 0 → 17 samples of a representative workload. These are two profiled pairs. When creating shapers in the empty form, 4.x also had a single sample of DirectWrite under `SKFont.GetGlyphWidths`.

SkiaSharp 4.x increased the cost of first use of glyphs for the native Segoe UI Emoji font. In isolation without RichTextKit and HarfBuzzSharp, creating the first `SKTextBlob` with a title sample increased from 2,16 to 12,68 ms. After warming up, both medians were 0,01 ms. In the full stack with the same font, the first measurement and shaping of RichTextKit was 24,68 → 24,28 ms, and the first `Paint` with `Flush` 3,40 → 19,91 ms. Direct shaping of HarfBuzz on Segoe UI took 1,84 → 1,42 ms. Direct trials include costs of the first managed and native calls in each interval.

In isolation, the cost of Skia loading and version read was 1,94 → 1,71 ms, creation `SKSurface` 6,28 → 2,16 ms, and canvas download plus first clear 2,45 → 2,47 ms. The first `SKPaint` cost 0,16 → 2,30 ms, and path preparation 0,11 → 0,28 ms. UI times between JIT start event and code load for all registered modules increased by approximately 1 ms in both profiled scenarios. This includes nearly 42–45 ms of shared work from the first paint and does not explain the magnitude of the difference. The data do not identify a specific internal cache, function DirectWrite, or all native allocations. The cause was narrowed to the path of first use and glyph drawing. The cost remained within the measured interval.

<a name="cpu-podczas-przewijania"></a>

### CPU usage during scrolling

CPU time of the investigated process was 953,13 / 1 000,00 / 1 187,50 ms in 3.x and 1 156,25 / 1 031,25 / 1 078,13 ms in 4.x. Differences in pairs were +203,13, +31,25 and −109,38 ms. The new median is 1 000,00 → 1 078,13 ms. Ranges overlap. The earlier series 968,75 → 1 250,00 ms remains in the register. Its growth magnitude was not reproduced.

Native counters `GetThreadTimes` indicated two working threads. In a separate ETW pair, these were UI and runtime-named `.NET Tiered Compilation Worker`. In the window of 120 measured UI frames, there were 565 → 580 CPU samples, and worker JIT 869 → 878. In the worker 546 → 537 samples, leaf was `clrjit`. On UI 190 → 199 samples, leaf was `libskiasharp`, and 166 → 167 leaf in Windows kernel. Stacks related to drawing, text, and dispatcher handling appeared in both versions. No significant CPU activity ThreadPool or finalization was observed in this pair. Dispatcher wait does not consume CPU time measured by kernel execution sampling. Samples do not measure wait duration. Process CPU time in the profiled pair alone was 1 218,75 → 1 234,38 ms. The trace serves to identify threads and work areas. Profiler overhead and a single pair limit conclusions about the difference. [CPU collection method in Visual Studio](https://learn.microsoft.com/en-us/visualstudio/profiling/profile-apps-from-command-line).

Entry 35,77% in historical topN is a method generated for `System.Buffers.SharedArrayPool<ushort>`. It calls `Trim()` from a callback registered during the first initialization of TLS buckets. In file 4.x, there was one raw stack `Type=External` on 1 850, with `Gen2GcCallback.Finalize` and `GC.RunFinalizers`, in the only read of this thread. At 740,097 ms, it fit within finalization events 738,882–740,156 ms after Gen0. The callback name reflects the registration cycle. Its first execution may occur after an earlier generation. The interval of the entire finalization batch lasted approx. 1,27 ms. Aggregation of time between samples assigned disproportionate weight to the lone stack, and the ETW trace showed only 1 → 2 samples on the finalizer in the rolling phase. There is no basis for treating this entry as the cause of CPU increase or for changing ArrayPool and GC. [Source SharedArrayPool in .NET 10](https://github.com/dotnet/runtime/blob/v10.0.5/src/libraries/System.Private.CoreLib/src/System/Buffers/SharedArrayPool.cs) · [Source Gen2GcCallback](https://github.com/dotnet/runtime/blob/main/src/libraries/System.Private.CoreLib/src/System/Gen2GcCallback.cs) · [Sample aggregation method EventPipe](https://github.com/microsoft/perfview/blob/main/src/TraceEvent/Computers/SampleProfilerThreadTimeComputer.cs).

### Integration recommendation

**GO WITH KNOWN PERFORMANCE REGRESSIONS — owner acceptance for develop/2.0.0.** Original baseline, prior qualification, game measurements, and new raw data are preserved. The round did not deliver a safe production fix. Title cleanup was an isolating path attempt, so it does not change the product interface. The first paint cost regression is reproducible and affects the studied Windows software stack. Migration functional qualification, including Designer and physical Android, retains prior provenance. 28 November 2026 owner accepted documented first paint Windows for integration after current CI PR #560. Decision on final release parameters remains separate. [#561](https://github.com/ProGraMajster/ModernFormsNext/issues/561) tracks re-evaluation before publication. Android remains Experimental, and physical ARM64 evidence includes pages 4 KiB.

Further optimization can be limited to the first-use glyph reproducer in native Skia/DirectWrite. Symbols or vendor code verification would be needed to determine functions and cache. If significant CPU cost persists after extended application runtime, comparison may separately cover the active tiered JIT period and a separate stabilized interval. [Diagnostic session archive](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-targeted.zip) · [Measurement register](performance-benchmarks.json).
