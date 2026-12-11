using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using ModernFormsNext;
using ModernFormsNext.DataBinding;

bool matchedActivation = args is [_, "--matched-activation", "bound" or "unbound"];
if (args.Length != 1 && !matchedActivation) return 2;
using var receipt = new FileStream(args[0], FileMode.CreateNew);
using var panel = new Panel { BindingContext = new BindingContext() };
using var host = new SkiaControlSurface(panel);
host.Resize(640, 480);
using var process = Process.GetCurrentProcess();
const int count = 10_000;

Measure("firstBinding", () =>
{
    using var label = panel.Controls.Add(new Label());
    var model = new SourceValue();
    Bind(label, model);
    Require(label.Text == "initial");
});
if (matchedActivation)
{
    MeasureMatchedActivation(bound: args[2] == "bound");
    return 0;
}

var rows = new (Label Target, SourceValue Source)[count];
panel.SuspendLayout();
try
{
    Measure("activateTenThousand", () =>
    {
        for (int i = 0; i < count; i++)
        {
            var label = panel.Controls.Add(new Label());
            var model = new SourceValue();
            Bind(label, model);
            rows[i] = (label, model);
        }
        Require(rows.All(row => row.Target.Text == "initial"));
    });
    Measure("sourceNotificationsTenThousand", () =>
    {
        foreach (var (target, source) in rows)
        {
            source.Value = "source update";
            Require(target.Text == source.Value);
        }
    });
    Measure("twoWayTenThousand", () =>
    {
        foreach (var (target, source) in rows)
        {
            target.Text = "target edit";
            Require(source.Value == target.Text);
        }
    });
}
finally
{
    panel.ResumeLayout(performLayout: false);
}
Measure("rebindOneRealizedLabelOneThousandTimes", () =>
{
    var label = rows[0].Target;
    for (int i = 0; i < 1000; i++)
    {
        var old = rows[i].Source;
        var source = rows[i + 1].Source;
        label.DataBindings.Clear();
        Bind(label, source);
        old.Value = "stale";
        Require(label.Text == source.Value);
    }
});
var accessorSource = new SourceValue();
var descriptor = TypeDescriptor.GetProperties(accessorSource)[nameof(SourceValue.Value)]!;
Func<SourceValue, string> typedAccessor = static source => source.Value;
for (int i = 0; i < 1000; i++)
{
    Require((string?)descriptor.GetValue(accessorSource) == typedAccessor(accessorSource));
}
Measure("cachedDescriptorReadsTenThousand", () =>
{
    int length = 0;
    for (int i = 0; i < count; i++)
        length += ((string)descriptor.GetValue(accessorSource)!).Length;
    Require(length == count * accessorSource.Value.Length);
});
Measure("typedDelegateReadsTenThousand", () =>
{
    int length = 0;
    for (int i = 0; i < count; i++)
        length += typedAccessor(accessorSource).Length;
    Require(length == count * accessorSource.Value.Length);
});
return 0;

static void Bind(Label label, SourceValue source) =>
    label.DataBindings.Add(nameof(Label.Text), source, nameof(SourceValue.Value),
        formattingEnabled: true, updateMode: DataSourceUpdateMode.OnPropertyChanged);

static void Require(bool expected)
{
    if (!expected)
        throw new InvalidOperationException("The existing binding contract did not produce the expected value.");
}

void MeasureMatchedActivation(bool bound)
{
    var controls = new (Label Target, SourceValue Source)[count];
    panel.SuspendLayout();
    try
    {
        string workload = bound ? "matchedActivationBoundTenThousand" : "matchedActivationUnboundTenThousand";
        Measure(workload, () =>
        {
            for (int i = 0; i < count; i++)
            {
                var label = panel.Controls.Add(new Label());
                var model = new SourceValue();
                if (bound)
                    Bind(label, model);
                else
                    label.Text = model.Value;

                controls[i] = (label, model);
            }
            Require(controls.All(row => row.Target.Text == "initial"));
        });
    }
    finally
    {
        panel.ResumeLayout(performLayout: false);
    }
}

void Measure(string workload, Action action)
{
    process.Refresh();
    long startPrivate = process.PrivateMemorySize64;
    long bytes = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    action();
    double milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
    process.Refresh();
    byte[] row = JsonSerializer.SerializeToUtf8Bytes(new {
        workload, milliseconds, allocated, privateDelta = process.PrivateMemorySize64 - startPrivate,
        runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription
    });
    receipt.Write(row);
    receipt.WriteByte(10);
}

sealed class SourceValue : INotifyPropertyChanged
{
    private string value = "initial";
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Value
    {
        get => value;
        set
        {
            if (this.value == value) return;
            this.value = value;
            PropertyChanged?.Invoke(this, new(nameof(Value)));
        }
    }
}
