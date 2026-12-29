#:property PublishAot=false

using System.Diagnostics;
using System.Globalization;
using System.Reflection;

// Bind once, outside measurement. The baseline uses the original instance predicate
// from TextBoxDocument.DeleteText at 54b2aaf, without the surrounding UI work.
var baseline = new Baseline();
Func<string, int, int> lookup = args.Single() == "baseline"
    ? baseline.Previous
    : Assembly.LoadFrom(Path.GetFullPath(args.Single()))
        .GetType("ModernFormsNext.TextBoxDocument", throwOnError: true)!
        .GetMethod("PreviousTextElementStart", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Func<string, int, int>>();

const int edits = 32;
foreach (int size in new[] { 100_000, 1_000_000 })
foreach (int caret in new[] { 64, size - 1 }) {
    // Replay the exact successive inputs without charging string.Remove to lookup.
    var versions = new string[edits + 1];
    versions[0] = new string('a', size);
    for (int i = 0; i < edits; i++)
        versions[i + 1] = versions[i].Remove(caret - i - 1, 1);

    Measure("lookup", () => {
        int position = caret;
        for (int i = 0; i < edits; i++)
            position = lookup(versions[i], position);
        if (position != caret - edits) throw new InvalidOperationException();
    });
    Measure("copy", () => {
        string text = versions[0];
        for (int i = 0; i < edits; i++)
            text = text.Remove(caret - i - 1, 1);
        GC.KeepAlive(text);
    });

    void Measure(string name, Action series)
    {
        series();
        var times = new double[7];
        var bytes = new double[times.Length];
        for (int i = 0; i < times.Length; i++) {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            series();
            long elapsed = Stopwatch.GetTimestamp() - start;
            bytes[i] = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)edits;
            times[i] = elapsed * 1e9 / Stopwatch.Frequency / edits;
        }
        Array.Sort(times);
        Array.Sort(bytes);
        Console.WriteLine($"{size} {caret} {name} {times[3]:F1} ns/op {bytes[3]:F1} B/op");
    }
}

sealed class Baseline
{
    private int cursor_index;

    internal int Previous(string text, int caret)
    {
        cursor_index = caret;
        return StringInfo.ParseCombiningCharacters(text).Last(index => index < cursor_index);
    }
}
