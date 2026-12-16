using System.Collections;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using ModernFormsNext.DataBinding;
using Xunit;

namespace ModernFormsNext.Testing.Tests;

public sealed class CompiledBindingSourceReadTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompiledReadsUseBindingNotificationsAndRetireWithTheRecycledBinding(bool coalesce)
    {
        using var host = ModernFormsTestHost.Create();
        var label = new Label { BindingContext = new BindingContext() };
        using var window = host.Show(label, 240, 80);
        var first = new Row("old");
        var second = new Row("new");
        int reads = 0;
        var accessor = CompiledBindingSourceAccessor.Create<Row, string>(nameof(Row.Value), source =>
        {
            reads++;
            return source.Value;
        });

        var binding = Binding.CreateWithCompiledSourceRead(nameof(Label.Text), first, accessor, coalesce);
        label.DataBindings.Add(binding);
        Assert.True(binding.IsBinding);
        Assert.Equal("old", label.Text);
        Assert.True(reads > 0);

        int before = reads;
        first.Value = "old update";
        Assert.Equal("old update", label.Text);
        Assert.True(reads > before);

        label.DataBindings.Clear();
        label.DataBindings.Add(Binding.CreateWithCompiledSourceRead(nameof(Label.Text), second, accessor, coalesce));
        Assert.Equal("new", label.Text);

        before = reads;
        first.Value = "stale";
        Assert.Equal("new", label.Text);
        Assert.Equal(before, reads);
        second.Value = "live";
        Assert.Equal("live", label.Text);
        Assert.True(reads > before);
    }

    [Fact]
    public void CompiledContextSweepsRetiredManagersAfterCollection()
    {
        using var host = ModernFormsTestHost.Create();
        var context = new BindingContext();
        var label = new Label { BindingContext = context };
        using var window = host.Show(label, 240, 80);

        var retired = new Row("old");
        RegisterWeakManager(context, retired);
        Assert.True(context.Contains(retired));
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);

        var live = new Row("live");
        var accessor = CompiledBindingSourceAccessor.Create<Row, string>(nameof(Row.Value), static row => row.Value);
        label.DataBindings.Add(Binding.CreateWithCompiledSourceRead(nameof(Label.Text), live, accessor, coalesceWeakManagerSweeps: true));
        Assert.False(context.Contains(retired));
        Assert.Same(context[live], label.DataBindings[0].BindingManagerBase);
        Assert.Equal("live", label.Text);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegisterWeakManager(BindingContext context, Row item)
        => GC.KeepAlive(context[item]);

    [Fact]
    public void ClassicCoalescingReleasesRetiredSourcesAcrossCollectionsAndLongRecycling()
    {
        using var host = ModernFormsTestHost.Create();
        var context = new BindingContext { CoalesceClassicWeakManagerSweeps = true };
        var label = new Label { BindingContext = context };
        using var window = host.Show(label, 240, 80);

        for (int generation = 0; generation <= GC.MaxGeneration; generation++) {
            var retired = RecycleClassicSources(label);
            GC.Collect(generation, GCCollectionMode.Forced, blocking: true);
            // A live manager must remain discoverable while the retired generations are reclaimed.
            var live = new Row("still bound");
            BindClassic(label, live);
            Assert.Same(context[live], label.DataBindings[0].BindingManagerBase);
            Assert.Equal(live.Value, label.Text);
            label.DataBindings.Clear();
            if (generation == GC.MaxGeneration) {
                Assert.False(retired.Source.TryGetTarget(out _));
                Assert.False(retired.Manager.TryGetTarget(out _));
            }
        }
        GC.KeepAlive(context);
    }

    [Fact]
    public void EnumeratingClassicContextPreservesMutabilityOfExposedWeakEntries()
    {
        var context = new BindingContext { CoalesceClassicWeakManagerSweeps = true };
        var old = new Row("old");
        var oldManager = context[old];
        var enumerator = (IDictionaryEnumerator)((IEnumerable)context).GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Same(oldManager, Assert.IsType<WeakReference>(enumerator.Value).Target);
        Assert.IsType<WeakReference>(enumerator.Value).Target = null;

        var live = new Row("live");
        var liveManager = context[live];
        Assert.False(context.Contains(old));
        Assert.Same(liveManager, context[live]);
        int visibleCount = ((ICollection)context).Count;
        Assert.Equal(1, visibleCount);
        Assert.Single(((IEnumerable)context).Cast<DictionaryEntry>());
        GC.KeepAlive(oldManager);
    }

    [Fact]
    public void ClassicCoalescingKeepsCustomDescriptorReads()
    {
        using var host = ModernFormsTestHost.Create();
        var context = new BindingContext { CoalesceClassicWeakManagerSweeps = true };
        var label = new Label { BindingContext = context };
        using var window = host.Show(label, 240, 80);
        var source = new DescriptorRow();
        label.DataBindings.Add(new Binding(nameof(Label.Text), source, "VirtualValue", true, DataSourceUpdateMode.Never));
        Assert.True(label.DataBindings[0].IsBinding);
        Assert.Equal("descriptor value", label.Text);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference<Row> Source, WeakReference<BindingManagerBase> Manager) RecycleClassicSources(Label label)
    {
        var source = new Row("original");
        BindClassic(label, source);
        var retired = (new WeakReference<Row>(source), new WeakReference<BindingManagerBase>(label.DataBindings[0].BindingManagerBase!));
        for (int i = 0; i < 2048; i++) {
            var next = new Row(i % 2 == 0 ? "even" : "odd");
            label.DataBindings.Clear();
            BindClassic(label, next);
            source.Value = "retired notification";
            Assert.Equal(next.Value, label.Text);
            source = next;
        }
        label.DataBindings.Clear();
        return retired;
    }

    private static void BindClassic(Label label, Row row)
        => label.DataBindings.Add(new Binding(nameof(Label.Text), row, nameof(Row.Value), true, DataSourceUpdateMode.Never));

    private sealed class DescriptorRow : CustomTypeDescriptor
    {
        private static readonly PropertyDescriptorCollection Descriptors = new([new VirtualValueProperty()], readOnly: true);
        public override PropertyDescriptorCollection GetProperties() => Descriptors;
        public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes) => Descriptors;
        public override object GetPropertyOwner(PropertyDescriptor? pd) => this;

        private sealed class VirtualValueProperty() : PropertyDescriptor("VirtualValue", null)
        {
            public override Type ComponentType => typeof(DescriptorRow);
            public override Type PropertyType => typeof(string);
            public override bool IsReadOnly => true;
            public override bool CanResetValue(object component) => false;
            public override object GetValue(object? component) => "descriptor value";
            public override void ResetValue(object component) => throw new NotSupportedException();
            public override void SetValue(object? component, object? value) => throw new NotSupportedException();
            public override bool ShouldSerializeValue(object component) => false;
        }
    }

    [Fact]
    public void IncompatibleModelFallsBackToItsDescriptor()
    {
        using var host = ModernFormsTestHost.Create();
        var label = new Label { BindingContext = new BindingContext() };
        using var window = host.Show(label, 240, 80);

        var accessor = CompiledBindingSourceAccessor.Create<Row, string>(nameof(Row.Value),
            _ => throw new InvalidOperationException("The getter cannot read a different model type."));
        var actual = new OtherRow("descriptor value");

        label.DataBindings.Add(Binding.CreateWithCompiledSourceRead(nameof(Label.Text), actual, accessor));
        Assert.Equal("descriptor value", label.Text);
    }

    private sealed class Row(string value) : INotifyPropertyChanged
    {
        private string current = value;
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Value
        {
            get => current;
            set
            {
                if (current == value)
                    return;
                current = value;
                PropertyChanged?.Invoke(this, new(nameof(Value)));
            }
        }
    }

    private sealed class OtherRow(string value)
    {
        public string Value => value;
    }
}
