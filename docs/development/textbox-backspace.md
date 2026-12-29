# Measuring TextBox Backspace

The old lookup in `TextBoxDocument.DeleteText` indexed every text element,
including the suffix after the caret. The replacement walks back to a
guaranteed boundary between two ASCII characters (except CRLF) or the
beginning. A single ASCII character could have a Unicode Prepend character
on its left. From that boundary, .NET segments the remaining prefix using
spans. This takes constant extra space and constant time between ordinary
ASCII neighbors. A prefix without a safe restart can take linear time per
edit. There is no index to rebuild after edits.

## Reproduce

From the checkout root in Bash with SDK 10.0.401, run the following commands.
Use the assembly in the test output so its dependencies are adjacent.

```bash
dotnet build ModernFormsNext.Tests -c Release -p:EnableWindowsTargeting=true
export DOTNET_TieredCompilation=0
dotnet run --file scripts/MeasureBackspace.cs -c Release -- baseline
dotnet run --file scripts/MeasureBackspace.cs -c Release -- ModernFormsNext.Tests/bin/Release/net10.0/ModernFormsNext.dll
```

The baseline reproduces the instance predicate and full
`StringInfo.ParseCombiningCharacters(...).Last(...)` expression from
`54b2aafdf747b8c5bb1c9abc2c8e5d8cc39a201b`. The candidate binds the compiled
internal method once before timing. Both use a delegate. For ASCII strings
of repeated `a`, replay 32 consecutive deletions from offset 64 or length
minus one. Precompute each successively shorter input for lookup. Separately
perform the same sequence of immutable `string.Remove` calls with known
offsets. Neither measurement creates controls, shapes text, lays out or
renders. The two measurements do not represent total key latency.

## Results

Codex Cloud, Debian 13 x64, AMD EPYC 9V45 (5 virtual CPUs), .NET 10.0.12,
Release. One warm-up series per case, then seven series of 32 operations.
Cells show median series time per operation in **ns/op** and median managed
allocation per operation in **B/op**, from `Stopwatch.GetTimestamp` and
`GC.GetAllocatedBytesForCurrentThread`. Values include loop and delegate
overhead. Short fast-path batches are close to timer resolution. The unchanged
copy code illustrates timing variability under different GC pressure.

| Length | Initial caret | Lookup before | Lookup after | Copy before | Copy after |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 100,000 | 64 | 2092926.4 / 400028.0 | 2.8 / 0 | 12080.2 / 199992 | 54334.2 / 199992 |
| 100,000 | 99,999 | 1485261.9 / 400067.2 | 2.8 / 0 | 8859.4 / 199992 | 26912.6 / 199992 |
| 1,000,000 | 64 | 20102665.2 / 4000028.0 | 2.8 / 0 | 314922.4 / 1999992 | 312813.6 / 1999992 |
| 1,000,000 | 999,999 | 18182774.7 / 4000028.0 | 2.8 / 0 | 259280.1 / 1999992 | 254998.0 / 1999992 |

A second paired run with the same commands and units:

| Length | Initial caret | Lookup before | Lookup after | Copy before | Copy after |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 100,000 | 64 | 1760002.9 / 400028.0 | 2.8 / 0 | 16009.8 / 199992 | 16167.5 / 199992 |
| 100,000 | 99,999 | 1391902.8 / 400048.5 | 2.8 / 0 | 8098.3 / 199992 | 17565.2 / 199992 |
| 1,000,000 | 64 | 19613153.9 / 4000028.0 | 2.8 / 0 | 350865.7 / 1999992 | 312834.0 / 1999992 |
| 1,000,000 | 999,999 | 15932688.7 / 4000028.0 | 2.8 / 0 | 425080.1 / 1999992 | 122552.6 / 1999992 |

The regression test in `TextBoxUnicodeEditingTests` measures eight actual
document edits after warm-up. It allows one string per edit plus 4096 bytes
of overhead. The old implementation allocated 4,808,632 B near the start
and 4,800,688 B near the end against a 1,632,768 B total budget. Both cases
pass after the change. The test has no wall-clock threshold.
