using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using ModernFormsNext;
using ModernFormsNext.DataBinding;

internal static class CompiledBindingComparison
{
    private const int Rows = 10_000;
    private const int RecycledRows = 128;
    private const int RecycleRounds = 8;
    private static readonly CompiledBindingSourceAccessor Accessor =
        CompiledBindingSourceAccessor.Create<SourceRow, string>(nameof(SourceRow.Value), static row => row.Value);

    internal static int Run(string output, string mode)
    {
        if (mode is not ("direct" or "classic" or "classic-context" or "compiled" or "compiled-context"))
            return 2;

        using var stream = File.Open(output, FileMode.CreateNew);
        using var writer = new StreamWriter(stream);
        using var process = Process.GetCurrentProcess();
        using var panel = new Panel { BindingContext = new BindingContext() };
        using var surface = new SkiaControlSurface(panel);
        surface.Resize(640, 480);

        // Each process gets the same first ordinary binding warmup.
        using (var warm = panel.Controls.Add(new Label()))
        {
            Attach(warm, new("warm"), "classic");
            Require(warm.Text == "warm");
        }

        panel.BindingContext!.CoalesceClassicWeakManagerSweeps = mode == "classic-context";
        panel.SuspendLayout();
        var rows = new (Label Target, SourceRow Source)[Rows];
        foreach (var workload in new[] { "activation", "notifications", "source-replacement", "recycling" })
        {
            var probe = Environment.GetEnvironmentVariable("MFN_LAB_BINDING_DETAIL") == "1"
                ? BindingCostProbe.Start() : null;
            process.Refresh();
            long memory = process.PrivateMemorySize64;
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            long started = Stopwatch.GetTimestamp();
            switch (workload)
            {
                case "activation":
                    for (int i = 0; i < rows.Length; i++)
                    {
                        var target = panel.Controls.Add(new Label());
                        var source = new SourceRow("initial");
                        Attach(target, source, mode);
                        rows[i] = (target, source);
                        Require(target.Text == source.Value);
                    }
                    break;
                case "notifications":
                    foreach (var (target, source) in rows)
                    {
                        Update(target, source, mode, "updated");
                        Require(target.Text == source.Value);
                    }
                    break;
                case "source-replacement":
                    for (int i = 0; i < rows.Length; i++)
                    {
                        var (target, oldSource) = rows[i];
                        var next = new SourceRow("replacement");
                        Replace(target, oldSource, next, mode);
                        rows[i] = (target, next);
                    }
                    break;
                case "recycling":
                    for (int round = 0; round < RecycleRounds; round++)
                        for (int i = 0; i < RecycledRows; i++)
                        {
                            using var recycling = BindingCostProbe.Measure(BindingCostProbe.Phase.Recycling);
                            var (target, oldSource) = rows[i];
                            var next = new SourceRow(round % 2 == 0 ? "even" : "odd");
                            Replace(target, oldSource, next, mode);
                            Update(target, next, mode, "recycled update");
                            Require(target.Text == next.Value);
                            rows[i] = (target, next);
                        }
                    break;
            }

            double wallMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            process.Refresh();
            writer.WriteLine(JsonSerializer.Serialize(new
            {
                workload,
                mode,
                operations = workload == "recycling" ? RecycledRows * RecycleRounds : Rows,
                wallMs,
                allocatedBytes = allocated,
                phases = probe?.Complete(),
                privateDeltaBytes = process.PrivateMemorySize64 - memory,
                runtime = RuntimeInformation.FrameworkDescription
            }));
        }
        panel.ResumeLayout(performLayout: false);
        return 0;
    }

    private static void Attach(Label target, SourceRow source, string mode)
    {
        if (mode == "direct")
        {
            target.Text = source.Value;
            return;
        }

        Binding binding = mode is "compiled" or "compiled-context"
            ? Binding.CreateWithCompiledSourceRead(nameof(Label.Text), source, Accessor, coalesceWeakManagerSweeps: mode == "compiled-context")
            : new Binding(nameof(Label.Text), source, nameof(SourceRow.Value), formattingEnabled: true, DataSourceUpdateMode.Never);
        target.DataBindings.Add(binding);
        Require(binding.IsBinding);
    }

    private static void Update(Label target, SourceRow source, string mode, string value)
    {
        source.Value = value;
        if (mode == "direct")
            target.Text = value;
    }

    private static void Replace(Label target, SourceRow oldSource, SourceRow nextSource, string mode)
    {
        using var replacement = BindingCostProbe.Measure(BindingCostProbe.Phase.Replacement);
        if (mode != "direct")
            target.DataBindings.Clear();
        Attach(target, nextSource, mode);
        oldSource.Value = "retired notification";
        Require(target.Text == nextSource.Value);
    }

    private static void Require(bool expected)
    {
        if (!expected)
            throw new InvalidOperationException("The selected binding arm did not preserve the expected target value.");
    }

    private sealed class SourceRow(string initial) : INotifyPropertyChanged
    {
        private string value = initial;
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Value
        {
            get => value;
            set
            {
                if (this.value == value)
                    return;
                this.value = value;
                PropertyChanged?.Invoke(this, new(nameof(Value)));
            }
        }
    }
}
